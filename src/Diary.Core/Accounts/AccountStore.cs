using System.Data;
using System.Data.Common;
using System.Globalization;

namespace Diary.Core.Accounts;

/// <summary>
/// Сховище «Користувачі та підписки»: облікові записи, коди підтвердження e-mail і сесійні токени.
/// </summary>
public sealed class AccountStore
{
    private const string DateFormat = "yyyy-MM-dd'T'HH:mm:ss";
    private readonly DbConnection _connection;

    public AccountStore(DbConnection connection)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        if (_connection.State != ConnectionState.Open)
            _connection.Open();
        Execute("""
            CREATE TABLE IF NOT EXISTS users (
                id            INTEGER PRIMARY KEY AUTOINCREMENT,
                email         TEXT NOT NULL UNIQUE COLLATE NOCASE,
                login         TEXT NOT NULL UNIQUE COLLATE NOCASE,
                password_hash TEXT NOT NULL,
                confirmed     INTEGER NOT NULL DEFAULT 0,
                is_premium    INTEGER NOT NULL DEFAULT 0,
                created_at    TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS codes (
                email      TEXT NOT NULL COLLATE NOCASE,
                purpose    INTEGER NOT NULL,
                code       TEXT NOT NULL,
                expires_at TEXT NOT NULL,
                PRIMARY KEY (email, purpose)
            );
            CREATE TABLE IF NOT EXISTS sessions (
                token      TEXT PRIMARY KEY,
                user_id    INTEGER NOT NULL,
                expires_at TEXT NOT NULL
            );
            """);
    }

    public sealed record StoredUser(User User, string PasswordHash, bool Confirmed);

    public StoredUser? FindByEmail(string email) => FindOne("email = @v", email);

    public StoredUser? FindByLogin(string login) => FindOne("login = @v", login);

    public StoredUser? FindById(long id) => FindOne("id = @v", id);

    /// <summary>Створює непідтверджений запис або перезаписує попередній непідтверджений для цього e-mail.</summary>
    public long SaveUnconfirmed(string email, string login, string passwordHash, DateTime createdAt)
    {
        Execute("DELETE FROM users WHERE confirmed = 0 AND (email = @email OR login = @login)",
            ("@email", email), ("@login", login));
        using var cmd = Command("""
            INSERT INTO users (email, login, password_hash, confirmed, is_premium, created_at)
            VALUES (@email, @login, @hash, 0, 0, @created);
            SELECT last_insert_rowid();
            """, ("@email", email), ("@login", login), ("@hash", passwordHash), ("@created", Format(createdAt)));
        return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    public void Confirm(long userId) => Execute("UPDATE users SET confirmed = 1 WHERE id = @id", ("@id", userId));

    public void SetPasswordHash(long userId, string hash) =>
        Execute("UPDATE users SET password_hash = @hash WHERE id = @id", ("@hash", hash), ("@id", userId));

    public void DeleteUser(long userId)
    {
        var email = FindById(userId)?.User.Email;
        Execute("DELETE FROM sessions WHERE user_id = @id", ("@id", userId));
        if (email is not null)
            Execute("DELETE FROM codes WHERE email = @e", ("@e", email));
        Execute("DELETE FROM users WHERE id = @id", ("@id", userId));
    }

    public void SetPremium(long userId, bool isPremium) =>
        Execute("UPDATE users SET is_premium = @p WHERE id = @id", ("@p", isPremium ? 1 : 0), ("@id", userId));

    public void SaveCode(string email, CodePurpose purpose, string code, DateTime expiresAt) =>
        Execute("""
            INSERT INTO codes (email, purpose, code, expires_at) VALUES (@email, @purpose, @code, @exp)
            ON CONFLICT (email, purpose) DO UPDATE SET code = excluded.code, expires_at = excluded.expires_at
            """, ("@email", email), ("@purpose", (int)purpose), ("@code", code), ("@exp", Format(expiresAt)));

    public (string Code, DateTime ExpiresAt)? FindCode(string email, CodePurpose purpose)
    {
        using var cmd = Command("SELECT code, expires_at FROM codes WHERE email = @email AND purpose = @purpose",
            ("@email", email), ("@purpose", (int)purpose));
        using var r = cmd.ExecuteReader();
        return r.Read() ? (r.GetString(0), Parse(r.GetString(1))) : null;
    }

    public void DeleteCode(string email, CodePurpose purpose) =>
        Execute("DELETE FROM codes WHERE email = @email AND purpose = @purpose", ("@email", email), ("@purpose", (int)purpose));

    public void SaveSession(string token, long userId, DateTime expiresAt) =>
        Execute("INSERT INTO sessions (token, user_id, expires_at) VALUES (@t, @u, @e)",
            ("@t", token), ("@u", userId), ("@e", Format(expiresAt)));

    public (long UserId, DateTime ExpiresAt)? FindSession(string token)
    {
        using var cmd = Command("SELECT user_id, expires_at FROM sessions WHERE token = @t", ("@t", token));
        using var r = cmd.ExecuteReader();
        return r.Read() ? (r.GetInt64(0), Parse(r.GetString(1))) : null;
    }

    public void DeleteSession(string token) => Execute("DELETE FROM sessions WHERE token = @t", ("@t", token));

    private StoredUser? FindOne(string where, object value)
    {
        using var cmd = Command(
            $"SELECT id, email, login, is_premium, created_at, password_hash, confirmed FROM users WHERE {where}",
            ("@v", value));
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        var user = new User(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetInt64(3) == 1, Parse(r.GetString(4)));
        return new StoredUser(user, r.GetString(5), r.GetInt64(6) == 1);
    }

    private void Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var cmd = Command(sql, parameters);
        cmd.ExecuteNonQuery();
    }

    private DbCommand Command(string sql, params (string Name, object Value)[] parameters)
    {
        var cmd = _connection.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = name;
            p.Value = value;
            cmd.Parameters.Add(p);
        }
        return cmd;
    }

    private static string Format(DateTime value) => value.ToString(DateFormat, CultureInfo.InvariantCulture);

    private static DateTime Parse(string value) => DateTime.ParseExact(value, DateFormat, CultureInfo.InvariantCulture);
}

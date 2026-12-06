using System.Data;
using System.Data.Common;
using System.Globalization;

namespace Diary.Core.Notes;

/// <summary>
/// Шар зберігання нотаток (сховище «Нотатки та категорії»).
/// Приймає будь-яке ADO.NET-з'єднання; у застосунку та тестах — SQLite
/// (у тестах — Microsoft.Data.Sqlite з "Data Source=:memory:").
/// </summary>
public sealed class NoteRepository
{
    private const string DateFormat = "yyyy-MM-dd'T'HH:mm:ss";
    private readonly DbConnection _connection;

    public NoteRepository(DbConnection connection)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        if (_connection.State != ConnectionState.Open)
            _connection.Open();
        Execute("""
            CREATE TABLE IF NOT EXISTS notes (
                id         INTEGER PRIMARY KEY AUTOINCREMENT,
                user_id    TEXT    NOT NULL,
                title      TEXT    NOT NULL,
                text       TEXT    NOT NULL,
                category   TEXT    NULL,
                access     INTEGER NOT NULL,
                created_at TEXT    NOT NULL
            )
            """);
        // Учасники групових нотаток (з ким автор поділився нотаткою).
        Execute("""
            CREATE TABLE IF NOT EXISTS note_members (
                note_id INTEGER NOT NULL,
                user_id TEXT    NOT NULL,
                PRIMARY KEY (note_id, user_id)
            )
            """);
        // Модерація публічних нотаток: рядок є лише в нотаток з доступом Public.
        Execute("""
            CREATE TABLE IF NOT EXISTS note_reviews (
                note_id    INTEGER PRIMARY KEY,
                status     INTEGER NOT NULL,
                updated_at TEXT    NOT NULL
            )
            """);
    }

    /// <summary>Додає нотатку й повертає її id.</summary>
    public long Add(Note note)
    {
        using var cmd = Command("""
            INSERT INTO notes (user_id, title, text, category, access, created_at)
            VALUES (@user, @title, @text, @category, @access, @created);
            SELECT last_insert_rowid();
            """, note);
        return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    /// <summary>Оновлює назву, текст, категорію та доступ; false, якщо нотатки немає.</summary>
    public bool Update(Note note)
    {
        using var cmd = Command("""
            UPDATE notes SET title = @title, text = @text, category = @category, access = @access
            WHERE id = @id
            """, note);
        return cmd.ExecuteNonQuery() == 1;
    }

    /// <summary>Видаляє нотатку (SCRUM-19); якщо нотатки немає — NotFoundException.</summary>
    public void Delete(long id)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "DELETE FROM notes WHERE id = @id";
        AddParameter(cmd, "@id", id);
        if (cmd.ExecuteNonQuery() == 0)
            throw new NotFoundException($"Нотатку з id {id} не знайдено");
        SetMembers(id, []);
        ClearReview(id);
    }

    public Note? GetById(long id)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT id, user_id, title, text, category, access, created_at FROM notes WHERE id = @id";
        AddParameter(cmd, "@id", id);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    /// <summary>Нотатки користувача за період [from; to), від найновіших.</summary>
    public IReadOnlyList<Note> ListByPeriod(string userId, DateTime from, DateTime to)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            SELECT id, user_id, title, text, category, access, created_at FROM notes
            WHERE user_id = @user AND created_at >= @from AND created_at < @to
            ORDER BY created_at DESC, id DESC
            """;
        AddParameter(cmd, "@user", userId);
        AddParameter(cmd, "@from", Format(from));
        AddParameter(cmd, "@to", Format(to));
        using var reader = cmd.ExecuteReader();
        var result = new List<Note>();
        while (reader.Read())
            result.Add(Map(reader));
        return result;
    }

    /// <summary>Схвалені адміністратором публічні нотатки всіх користувачів (стрічка «Public»), від найновіших.</summary>
    public IReadOnlyList<Note> ListPublic() => ListPublicWithStatus(ReviewStatus.Approved, newestFirst: true);

    /// <summary>Публічні нотатки, що чекають на перевірку, від найстаріших (черга адміністратора).</summary>
    public IReadOnlyList<Note> ListPendingReview() => ListPublicWithStatus(ReviewStatus.Pending, newestFirst: false);

    /// <summary>Стан модерації публічної нотатки; нотатка без запису (збережена до появи модерації) вважається такою, що чекає.</summary>
    public ReviewStatus ReviewOfPublic(long noteId) => GetReview(noteId) ?? ReviewStatus.Pending;

    public void SetReview(long noteId, ReviewStatus status)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO note_reviews (note_id, status, updated_at) VALUES (@note, @status, @at)
            ON CONFLICT (note_id) DO UPDATE SET status = excluded.status, updated_at = excluded.updated_at
            """;
        AddParameter(cmd, "@note", noteId);
        AddParameter(cmd, "@status", (int)status);
        AddParameter(cmd, "@at", Format(DateTime.Now));
        cmd.ExecuteNonQuery();
    }

    public void ClearReview(long noteId)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "DELETE FROM note_reviews WHERE note_id = @note";
        AddParameter(cmd, "@note", noteId);
        cmd.ExecuteNonQuery();
    }

    public ReviewStatus? GetReview(long noteId)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT status FROM note_reviews WHERE note_id = @note";
        AddParameter(cmd, "@note", noteId);
        var value = cmd.ExecuteScalar();
        return value is null ? null : (ReviewStatus)Convert.ToInt32(value, CultureInfo.InvariantCulture);
    }

    /// <summary>Стани модерації нотаток користувача (для позначок «Pending» / «Rejected»).</summary>
    public IReadOnlyDictionary<long, ReviewStatus> ReviewsOf(string userId)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT r.note_id, r.status FROM note_reviews r JOIN notes n ON n.id = r.note_id WHERE n.user_id = @user";
        AddParameter(cmd, "@user", userId);
        using var reader = cmd.ExecuteReader();
        var result = new Dictionary<long, ReviewStatus>();
        while (reader.Read())
            result[reader.GetInt64(0)] = (ReviewStatus)reader.GetInt64(1);
        return result;
    }

    private IReadOnlyList<Note> ListPublicWithStatus(ReviewStatus status, bool newestFirst)
    {
        var order = newestFirst ? "DESC" : "ASC";
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = $"""
            SELECT n.id, n.user_id, n.title, n.text, n.category, n.access, n.created_at
            FROM notes n LEFT JOIN note_reviews r ON r.note_id = n.id
            WHERE n.access = {(int)AccessLevel.Public} AND COALESCE(r.status, {(int)ReviewStatus.Pending}) = {(int)status}
            ORDER BY n.created_at {order}, n.id {order}
            """;
        using var reader = cmd.ExecuteReader();
        var result = new List<Note>();
        while (reader.Read())
            result.Add(Map(reader));
        return result;
    }

    /// <summary>Замінює список учасників групової нотатки.</summary>
    public void SetMembers(long noteId, IEnumerable<string> userIds)
    {
        using var transaction = _connection.BeginTransaction();
        using (var delete = _connection.CreateCommand())
        {
            delete.Transaction = transaction;
            delete.CommandText = "DELETE FROM note_members WHERE note_id = @note";
            AddParameter(delete, "@note", noteId);
            delete.ExecuteNonQuery();
        }
        foreach (var userId in userIds.Distinct())
        {
            using var insert = _connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = "INSERT INTO note_members (note_id, user_id) VALUES (@note, @user)";
            AddParameter(insert, "@note", noteId);
            AddParameter(insert, "@user", userId);
            insert.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    /// <summary>Прибирає користувача з усіх групових нотаток (наприклад, після видалення акаунта).</summary>
    public void RemoveMemberEverywhere(string userId)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "DELETE FROM note_members WHERE user_id = @user";
        AddParameter(cmd, "@user", userId);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Id користувачів, з якими поділилися нотаткою.</summary>
    public IReadOnlyList<string> ListMembers(long noteId)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT user_id FROM note_members WHERE note_id = @note ORDER BY rowid";
        AddParameter(cmd, "@note", noteId);
        using var reader = cmd.ExecuteReader();
        var result = new List<string>();
        while (reader.Read())
            result.Add(reader.GetString(0));
        return result;
    }

    /// <summary>Групові нотатки інших авторів, якими поділилися з користувачем, від найновіших.</summary>
    public IReadOnlyList<Note> ListSharedWith(string userId)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = $"""
            SELECT n.id, n.user_id, n.title, n.text, n.category, n.access, n.created_at
            FROM notes n JOIN note_members m ON m.note_id = n.id
            WHERE m.user_id = @user AND n.access = {(int)AccessLevel.Group}
            ORDER BY n.created_at DESC, n.id DESC
            """;
        AddParameter(cmd, "@user", userId);
        using var reader = cmd.ExecuteReader();
        var result = new List<Note>();
        while (reader.Read())
            result.Add(Map(reader));
        return result;
    }

    private DbCommand Command(string sql, Note note)
    {
        var cmd = _connection.CreateCommand();
        cmd.CommandText = sql;
        AddParameter(cmd, "@id", note.Id);
        AddParameter(cmd, "@user", note.UserId);
        AddParameter(cmd, "@title", note.Title);
        AddParameter(cmd, "@text", note.Text);
        AddParameter(cmd, "@category", (object?)note.Category ?? DBNull.Value);
        AddParameter(cmd, "@access", (int)note.Access);
        AddParameter(cmd, "@created", Format(note.CreatedAt));
        return cmd;
    }

    private void Execute(string sql)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static void AddParameter(DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }

    private static string Format(DateTime value) => value.ToString(DateFormat, CultureInfo.InvariantCulture);

    private static Note Map(DbDataReader r) => new(
        r.GetInt64(0),
        r.GetString(1),
        r.GetString(2),
        r.GetString(3),
        r.IsDBNull(4) ? null : r.GetString(4),
        (AccessLevel)r.GetInt64(5),
        DateTime.ParseExact(r.GetString(6), DateFormat, CultureInfo.InvariantCulture));
}

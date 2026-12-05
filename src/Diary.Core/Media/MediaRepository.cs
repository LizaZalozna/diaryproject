using System.Data;
using System.Data.Common;
using System.Globalization;

namespace Diary.Core.Media;

/// <summary>Записи про медіафайли нотаток (таблиця media). Самі файли зберігає IFileStorage.</summary>
public sealed class MediaRepository
{
    private const string DateFormat = "yyyy-MM-dd'T'HH:mm:ss";
    private const string Columns = "id, note_id, user_id, kind, file_name, stored_name, size_bytes, created_at";
    private readonly DbConnection _connection;

    public MediaRepository(DbConnection connection)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        if (_connection.State != ConnectionState.Open)
            _connection.Open();
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS media (
                id          INTEGER PRIMARY KEY AUTOINCREMENT,
                note_id     INTEGER NOT NULL,
                user_id     TEXT    NOT NULL,
                kind        INTEGER NOT NULL,
                file_name   TEXT    NOT NULL,
                stored_name TEXT    NOT NULL UNIQUE,
                size_bytes  INTEGER NOT NULL,
                created_at  TEXT    NOT NULL
            )
            """;
        cmd.ExecuteNonQuery();
    }

    public long Add(MediaFile file)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO media (note_id, user_id, kind, file_name, stored_name, size_bytes, created_at)
            VALUES (@note, @user, @kind, @name, @stored, @size, @created);
            SELECT last_insert_rowid();
            """;
        AddParameter(cmd, "@note", file.NoteId);
        AddParameter(cmd, "@user", file.UserId);
        AddParameter(cmd, "@kind", (int)file.Kind);
        AddParameter(cmd, "@name", file.FileName);
        AddParameter(cmd, "@stored", file.StoredName);
        AddParameter(cmd, "@size", file.SizeBytes);
        AddParameter(cmd, "@created", file.CreatedAt.ToString(DateFormat, CultureInfo.InvariantCulture));
        return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    /// <summary>Файли нотатки в порядку додавання.</summary>
    public IReadOnlyList<MediaFile> ListByNote(long noteId) =>
        Query($"SELECT {Columns} FROM media WHERE note_id = @p ORDER BY id", noteId);

    /// <summary>Перше фото кожної нотатки користувача — для мініатюр у списку.</summary>
    public IReadOnlyDictionary<long, string> FirstPhotos(string userId) =>
        Query($"SELECT {Columns} FROM media WHERE user_id = @p AND kind = {(int)MediaKind.Photo} ORDER BY id", userId)
            .GroupBy(m => m.NoteId)
            .ToDictionary(g => g.Key, g => g.First().StoredName);

    /// <summary>Перше фото кожної з указаних нотаток (наприклад, чужих публічних).</summary>
    public IReadOnlyDictionary<long, string> FirstPhotosOfNotes(IEnumerable<long> noteIds)
    {
        var ids = noteIds.Distinct().ToList();
        var result = new Dictionary<long, string>();
        if (ids.Count == 0) return result;
        using var cmd = _connection.CreateCommand();
        var names = ids.Select((_, i) => "@n" + i).ToList();
        cmd.CommandText = $"SELECT note_id, stored_name FROM media WHERE kind = {(int)MediaKind.Photo} " +
                          $"AND note_id IN ({string.Join(", ", names)}) ORDER BY id";
        for (var i = 0; i < ids.Count; i++)
            AddParameter(cmd, names[i], ids[i]);
        using var r = cmd.ExecuteReader();
        while (r.Read())
            result.TryAdd(r.GetInt64(0), r.GetString(1));
        return result;
    }

    /// <summary>Скільки байтів займають усі файли користувача.</summary>
    public long UsedBytes(string userId)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT COALESCE(SUM(size_bytes), 0) FROM media WHERE user_id = @p";
        AddParameter(cmd, "@p", userId);
        return Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    public void Delete(long id)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "DELETE FROM media WHERE id = @p";
        AddParameter(cmd, "@p", id);
        cmd.ExecuteNonQuery();
    }

    private List<MediaFile> Query(string sql, object parameter)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = sql;
        AddParameter(cmd, "@p", parameter);
        using var r = cmd.ExecuteReader();
        var result = new List<MediaFile>();
        while (r.Read())
            result.Add(new MediaFile(
                r.GetInt64(0), r.GetInt64(1), r.GetString(2), (MediaKind)r.GetInt64(3), r.GetString(4), r.GetString(5),
                r.GetInt64(6), DateTime.ParseExact(r.GetString(7), DateFormat, CultureInfo.InvariantCulture)));
        return result;
    }

    private static void AddParameter(DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }
}

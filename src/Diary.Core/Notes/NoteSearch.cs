namespace Diary.Core.Notes;

/// <summary>Пошук і фільтрація нотаток (пакет «Пошук і категоризація», історія SCRUM-12).</summary>
public static class NoteSearch
{
    /// <summary>
    /// Шукає запит у назві й тексті без урахування регістру, фільтрує за рівнем доступу та категорією.
    /// Порожній запит або null-фільтр не обмежує результат. Результат — від найновіших.
    /// </summary>
    public static IReadOnlyList<Note> Filter(IEnumerable<Note> notes, string? query, AccessLevel? access, string? category)
    {
        var text = query?.Trim() ?? string.Empty;
        return notes
            .Where(n => text.Length == 0
                        || n.Title.Contains(text, StringComparison.InvariantCultureIgnoreCase)
                        || n.Text.Contains(text, StringComparison.InvariantCultureIgnoreCase))
            .Where(n => access is null || n.Access == access)
            .Where(n => string.IsNullOrWhiteSpace(category)
                        || string.Equals(n.Category, category, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .ToList();
    }
}

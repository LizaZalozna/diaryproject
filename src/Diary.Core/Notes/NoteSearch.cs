namespace Diary.Core.Notes;

/// <summary>Пошук і фільтрація нотаток (пакет «Пошук і категоризація», історія SCRUM-12).</summary>
public static class NoteSearch
{
    public static IReadOnlyList<Note> Filter(IEnumerable<Note> notes, string? query, AccessLevel? access, string? category)
    {
        throw new NotImplementedException();
    }
}

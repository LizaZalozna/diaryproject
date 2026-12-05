namespace Diary.Core.Notes;

/// <summary>Хто що може робити з нотаткою (рівні доступу, SCRUM-24).</summary>
public static class NoteAccess
{
    public static bool IsAuthor(Note note, string? userId) => note.UserId == userId;

    public static bool IsMember(Note note, string? userId, IReadOnlyCollection<string> members) =>
        note.Access == AccessLevel.Group && userId is not null && members.Contains(userId);

    /// <summary>
    /// Автор — будь-яку; учасник — групову; решта — лише публічну, схвалену модератором
    /// (адміністратор бачить і ті, що чекають на перевірку).
    /// </summary>
    public static bool CanView(Note note, string? userId, IReadOnlyCollection<string> members,
        ReviewStatus? review = ReviewStatus.Approved, bool isAdmin = false) =>
        IsAuthor(note, userId) || IsMember(note, userId, members)
        || (note.Access == AccessLevel.Public && (review == ReviewStatus.Approved || isAdmin));

    /// <summary>Редагувати може автор і учасники групової нотатки.</summary>
    public static bool CanEdit(Note note, string? userId, IReadOnlyCollection<string> members) =>
        IsAuthor(note, userId) || IsMember(note, userId, members);

    /// <summary>Видаляти, змінювати доступ і учасників може лише автор.</summary>
    public static bool CanManage(Note note, string? userId) => IsAuthor(note, userId);
}

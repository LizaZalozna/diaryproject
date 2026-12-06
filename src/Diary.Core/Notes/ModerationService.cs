namespace Diary.Core.Notes;

/// <summary>
/// Премодерація публічних нотаток: після збереження публічна нотатка чекає на перевірку,
/// у стрічці «Public» вона з'являється лише після схвалення адміністратором.
/// </summary>
public sealed class ModerationService
{
    public const string NotPendingMessage = "This note is not waiting for review";

    private readonly NoteRepository _notes;

    public ModerationService(NoteRepository notes) => _notes = notes;

    /// <summary>Викликається після кожного збереження нотатки автором.</summary>
    public void OnSaved(long noteId, AccessLevel access)
    {
        if (access == AccessLevel.Public)
            _notes.SetReview(noteId, ReviewStatus.Pending); // будь-яка зміна — повторна перевірка
        else
            _notes.ClearReview(noteId);
    }

    public void Approve(long noteId) => Decide(noteId, ReviewStatus.Approved);

    public void Reject(long noteId) => Decide(noteId, ReviewStatus.Rejected);

    private void Decide(long noteId, ReviewStatus decision)
    {
        var note = _notes.GetById(noteId) ?? throw new NotFoundException($"Note with id {noteId} not found");
        if (note.Access != AccessLevel.Public || _notes.ReviewOfPublic(noteId) != ReviewStatus.Pending)
            throw new ValidationException(NotPendingMessage);
        _notes.SetReview(noteId, decision);
    }
}

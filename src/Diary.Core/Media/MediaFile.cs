namespace Diary.Core.Media;

/// <summary>Медіафайл, прикріплений до нотатки. StoredName — ім'я файлу у сховищі (випадкове, не збігається з FileName).</summary>
public sealed record MediaFile(
    long Id,
    long NoteId,
    string UserId,
    MediaKind Kind,
    string FileName,
    string StoredName,
    long SizeBytes,
    DateTime CreatedAt);

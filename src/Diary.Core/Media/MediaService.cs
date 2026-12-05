using Diary.Core.Storage;

namespace Diary.Core.Media;

/// <summary>
/// Завантаження й видалення медіа нотаток з урахуванням ліміту сховища (SCRUM-39).
/// Після кожного завантаження StorageService перевіряє заповнення й за потреби надсилає попередження.
/// </summary>
public sealed class MediaService
{
    public const string NoSpaceMessage = "Недостатньо місця у сховищі: файл не завантажено";

    private readonly MediaRepository _repository;
    private readonly IFileStorage _files;
    private readonly MediaValidator _validator;
    private readonly StorageService _storage;

    public MediaService(MediaRepository repository, IFileStorage files, MediaValidator validator, StorageService storage)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _files = files ?? throw new ArgumentNullException(nameof(files));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _storage = storage ?? throw new ArgumentNullException(nameof(storage));
    }

    public long UsedBytes(string userId) => _repository.UsedBytes(userId);

    public IReadOnlyList<MediaFile> ListByNote(long noteId) => _repository.ListByNote(noteId);

    public IReadOnlyDictionary<long, string> FirstPhotos(string userId) => _repository.FirstPhotos(userId);

    public IReadOnlyDictionary<long, string> FirstPhotosOfNotes(IEnumerable<long> noteIds) => _repository.FirstPhotosOfNotes(noteIds);

    public long LimitBytes(bool isPremium) => _storage.LimitFor(isPremium);

    /// <summary>
    /// Перевіряє файл до завантаження: тип, розмір і вільне місце
    /// (pendingBytes — файли, уже обрані у формі, але ще не збережені).
    /// </summary>
    public MediaKind EnsureCanAdd(string userId, bool isPremium, string fileName, long sizeBytes, long pendingBytes = 0)
    {
        var kind = _validator.Validate(fileName, sizeBytes);
        var used = _repository.UsedBytes(userId) + pendingBytes;
        if (!StorageLimit.CanUpload(used, sizeBytes, _storage.LimitFor(isPremium)))
            throw new ValidationException(NoSpaceMessage);
        return kind;
    }

    public MediaFile Upload(string userId, bool isPremium, long noteId, string fileName, Stream content, long sizeBytes)
    {
        var kind = EnsureCanAdd(userId, isPremium, fileName, sizeBytes);
        var storedName = Guid.NewGuid().ToString("N") + Path.GetExtension(fileName).ToLowerInvariant();
        _files.Save(storedName, content);

        var file = new MediaFile(0, noteId, userId, kind, Path.GetFileName(fileName), storedName, sizeBytes, DateTime.Now);
        file = file with { Id = _repository.Add(file) };

        CheckUsage(userId, isPremium);
        return file;
    }

    public void Remove(MediaFile file)
    {
        _repository.Delete(file.Id);
        _files.Delete(file.StoredName);
    }

    public void RemoveAllForNote(long noteId)
    {
        foreach (var file in _repository.ListByNote(noteId))
            Remove(file);
    }

    /// <summary>Перевірка заповнення (наприклад, після зміни підписки); попередження надсилає StorageService.</summary>
    public StorageStatus CheckUsage(string userId, bool isPremium) =>
        _storage.CheckUsage(userId, _repository.UsedBytes(userId), isPremium);
}

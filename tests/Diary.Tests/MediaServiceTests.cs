using Diary.Core;
using Diary.Core.Media;
using Diary.Core.Storage;
using Microsoft.Data.Sqlite;
using Moq;

namespace Diary.Tests;

/// <summary>MediaService: справжня SQLite у пам'яті, файлове сховище — фейк у пам'яті, сповіщення — мок.</summary>
public sealed class MediaServiceTests : IDisposable
{
    private const string UserId = "user-1";
    private const long Limit = 1000; // маленький ліміт, щоб легко перевіряти межі

    private readonly SqliteConnection _connection;
    private readonly MediaRepository _repository;
    private readonly FakeFileStorage _files = new();
    private readonly Mock<INotifier> _notifier = new();
    private readonly MediaService _service;

    public MediaServiceTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        _repository = new MediaRepository(_connection);
        var storage = new StorageService(_notifier.Object, isPremium => isPremium ? Limit * 10 : Limit);
        _service = new MediaService(_repository, _files, new MediaValidator(), storage);
    }

    public void Dispose() => _connection.Dispose();

    private MediaFile Upload(long size, string name = "photo.jpg", long noteId = 1, bool premium = false) =>
        _service.Upload(UserId, premium, noteId, name, new MemoryStream(new byte[size]), size);

    [Fact]
    public void Upload_SavesFileAndRecord()
    {
        var file = Upload(100);

        Assert.True(_files.Stored.ContainsKey(file.StoredName));
        Assert.EndsWith(".jpg", file.StoredName);
        Assert.Equal(MediaKind.Photo, file.Kind);
        Assert.Equal(100, _service.UsedBytes(UserId));
        Assert.Single(_repository.ListByNote(1));
    }

    [Fact]
    public void Upload_UpToLimit_IsAllowed()
    {
        Upload(900);
        Upload(100);

        Assert.Equal(Limit, _service.UsedBytes(UserId));
    }

    [Fact]
    public void Upload_OverLimit_IsRejectedAndNothingSaved()
    {
        Upload(900);

        var ex = Assert.Throws<ValidationException>(() => Upload(101));

        Assert.Equal(MediaService.NoSpaceMessage, ex.Message);
        Assert.Single(_files.Stored);
        Assert.Equal(900, _service.UsedBytes(UserId));
    }

    [Fact]
    public void Upload_UnsupportedType_IsRejected()
    {
        Assert.Throws<ValidationException>(() => Upload(10, "virus.exe"));
        Assert.Empty(_files.Stored);
    }

    [Fact]
    public void Upload_ReachingWarningLevel_SendsWarningOnce()
    {
        Upload(500);
        Upload(300); // 80 %
        Upload(100); // 90 %, статус не змінився

        _notifier.Verify(n => n.Send(UserId, StorageService.WarningMessage), Times.Once);
    }

    [Fact]
    public void Upload_BelowWarningLevel_SendsNothing()
    {
        Upload(799);

        _notifier.Verify(n => n.Send(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void PremiumUser_HasLargerLimit()
    {
        Upload(5000, premium: true);

        Assert.Equal(Limit * 10, _service.LimitBytes(isPremium: true));
        Assert.Equal(5000, _service.UsedBytes(UserId));
    }

    [Fact]
    public void EnsureCanAdd_CountsPendingFiles()
    {
        Assert.Throws<ValidationException>(() =>
            _service.EnsureCanAdd(UserId, false, "photo.jpg", 600, pendingBytes: 500));
    }

    [Fact]
    public void CheckUsage_AfterLosingPremium_SendsExceeded()
    {
        Upload(5000, premium: true);

        var status = _service.CheckUsage(UserId, isPremium: false);

        Assert.Equal(StorageStatus.Exceeded, status);
        _notifier.Verify(n => n.Send(UserId, StorageService.ExceededMessage), Times.Once);
    }

    [Fact]
    public void RemoveAllForNote_DeletesFilesAndFreesSpace()
    {
        Upload(100, noteId: 1);
        Upload(200, "clip.mp4", noteId: 1);
        var other = Upload(50, noteId: 2);

        _service.RemoveAllForNote(1);

        Assert.Equal(50, _service.UsedBytes(UserId));
        Assert.Equal(other.StoredName, Assert.Single(_files.Stored).Key);
    }

    [Fact]
    public void FirstPhotos_ReturnsFirstPhotoPerNote()
    {
        Upload(10, "clip.mp4", noteId: 1);
        var first = Upload(10, "a.png", noteId: 1);
        Upload(10, "b.png", noteId: 1);
        var second = Upload(10, "c.jpg", noteId: 2);

        var photos = _repository.FirstPhotos(UserId);

        Assert.Equal(first.StoredName, photos[1]);
        Assert.Equal(second.StoredName, photos[2]);
    }

    private sealed class FakeFileStorage : IFileStorage
    {
        public Dictionary<string, byte[]> Stored { get; } = new();

        public void Save(string storedName, Stream content)
        {
            using var copy = new MemoryStream();
            content.CopyTo(copy);
            Stored[storedName] = copy.ToArray();
        }

        public void Delete(string storedName) => Stored.Remove(storedName);
    }

    [Fact]
    public void FirstPhotos_ByNoteIds_ReturnsOnlyRequestedNotes()
    {
        var first = Upload(10, "a.png", noteId: 1);
        Upload(10, "b.png", noteId: 1);
        Upload(10, "c.jpg", noteId: 2);
        Upload(10, "clip.mp4", noteId: 3);

        var photos = _service.FirstPhotosOfNotes([1L, 3L]);

        Assert.Equal(first.StoredName, Assert.Single(photos).Value);
        Assert.Empty(_service.FirstPhotosOfNotes([]));
    }
}

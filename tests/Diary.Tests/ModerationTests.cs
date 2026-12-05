using Diary.Core;
using Diary.Core.Accounts;
using Diary.Core.Notes;
using Microsoft.Data.Sqlite;

namespace Diary.Tests;

/// <summary>Премодерація публічних нотаток і обліковий запис адміністратора.</summary>
public sealed class ModerationTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly NoteRepository _notes;
    private readonly ModerationService _moderation;

    public ModerationTests()
    {
        _connection.Open();
        _notes = new NoteRepository(_connection);
        _moderation = new ModerationService(_notes);
    }

    public void Dispose() => _connection.Dispose();

    private long AddPublic(string title = "Публічна")
    {
        var id = _notes.Add(new Note(0, "1", title, "Текст", "Study", AccessLevel.Public, DateTime.Now));
        _moderation.OnSaved(id, AccessLevel.Public);
        return id;
    }

    [Fact]
    public void SavedPublicNote_IsPendingAndNotInFeed()
    {
        var id = AddPublic();

        Assert.Equal(ReviewStatus.Pending, _notes.GetReview(id));
        Assert.Empty(_notes.ListPublic());
        Assert.Equal([id], _notes.ListPendingReview().Select(n => n.Id));
    }

    [Fact]
    public void Approve_PublishesNote()
    {
        var id = AddPublic();

        _moderation.Approve(id);

        Assert.Equal(ReviewStatus.Approved, _notes.GetReview(id));
        Assert.Equal([id], _notes.ListPublic().Select(n => n.Id));
        Assert.Empty(_notes.ListPendingReview());
    }

    [Fact]
    public void Reject_KeepsNoteOutOfFeed()
    {
        var id = AddPublic();

        _moderation.Reject(id);

        Assert.Equal(ReviewStatus.Rejected, _notes.GetReview(id));
        Assert.Empty(_notes.ListPublic());
        Assert.Empty(_notes.ListPendingReview());
    }

    [Fact]
    public void EditingApprovedNote_SendsItBackToReview()
    {
        var id = AddPublic();
        _moderation.Approve(id);

        _moderation.OnSaved(id, AccessLevel.Public);

        Assert.Equal(ReviewStatus.Pending, _notes.GetReview(id));
        Assert.Empty(_notes.ListPublic());
    }

    [Fact]
    public void MakingNotePrivate_ClearsReview()
    {
        var id = AddPublic();

        _moderation.OnSaved(id, AccessLevel.Private);

        Assert.Null(_notes.GetReview(id));
    }

    [Fact]
    public void Approve_NoteThatIsNotPending_Throws()
    {
        var id = AddPublic();
        _moderation.Approve(id);

        var ex = Assert.Throws<ValidationException>(() => _moderation.Approve(id));
        Assert.Equal(ModerationService.NotPendingMessage, ex.Message);
    }

    [Fact]
    public void Approve_MissingNote_Throws()
    {
        Assert.Throws<NotFoundException>(() => _moderation.Approve(999));
    }

    [Fact]
    public void ReviewsOf_ReturnsStatusesOfUsersNotes()
    {
        var first = AddPublic("Перша");
        var second = AddPublic("Друга");
        _moderation.Reject(second);

        var reviews = _notes.ReviewsOf("1");

        Assert.Equal(ReviewStatus.Pending, reviews[first]);
        Assert.Equal(ReviewStatus.Rejected, reviews[second]);
    }

    [Fact]
    public void Access_PendingPublicNote_VisibleToAuthorAndAdminOnly()
    {
        var note = new Note(1, "author", "Т", "Т", "Study", AccessLevel.Public, DateTime.Now);

        Assert.True(NoteAccess.CanView(note, "author", [], ReviewStatus.Pending));
        Assert.False(NoteAccess.CanView(note, "other", [], ReviewStatus.Pending));
        Assert.True(NoteAccess.CanView(note, "admin", [], ReviewStatus.Pending, isAdmin: true));
        Assert.True(NoteAccess.CanView(note, "other", [], ReviewStatus.Approved));
    }

    [Fact]
    public void AdminAccount_IsCreatedOnceAndRecognised()
    {
        var store = new AccountStore(_connection);
        var hasher = new PasswordHasher();
        var admin = new AdminAccount("admin");

        admin.EnsureCreated(store, hasher, "admin@diary.local", "Admin123");
        admin.EnsureCreated(store, hasher, "admin@diary.local", "Admin123");

        var stored = store.FindByLogin("admin");
        Assert.NotNull(stored);
        Assert.True(stored.Confirmed);
        Assert.True(hasher.Verify("Admin123", stored.PasswordHash));
        Assert.True(admin.IsAdmin(stored.User));
        Assert.False(admin.IsAdmin(stored.User with { Login = "vlad" }));
        Assert.False(admin.IsAdmin(null));
    }
}

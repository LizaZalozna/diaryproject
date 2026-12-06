using System.Globalization;
using Diary.Core;
using Diary.Core.Accounts;
using Diary.Core.Media;
using Diary.Core.Notes;
using Diary.Core.Storage;
using Microsoft.Data.Sqlite;
using Moq;

namespace Diary.Tests;

/// <summary>Зміна пароля й видалення облікового запису з профілю.</summary>
public sealed class AccountManagementTests : IDisposable
{
    private const string Password = "Qwerty123";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly AccountStore _store;
    private readonly PasswordHasher _hasher = new();
    private readonly AuthService _auth;
    private readonly NoteRepository _notes;
    private readonly MemoryFiles _files = new();
    private readonly MediaService _media;
    private readonly AccountDeletion _deletion;
    private readonly long _vlad, _liza;

    public AccountManagementTests()
    {
        _connection.Open();
        _store = new AccountStore(_connection);
        _auth = new AuthService(_store, new CredentialsValidator(), _hasher, Mock.Of<IMailSender>());
        _notes = new NoteRepository(_connection);
        _media = new MediaService(new MediaRepository(_connection), _files, new MediaValidator(),
            new StorageService(Mock.Of<INotifier>()));
        _deletion = new AccountDeletion(_auth, _notes, _media);
        _vlad = CreateUser("vlad");
        _liza = CreateUser("liza");
    }

    public void Dispose() => _connection.Dispose();

    private long CreateUser(string login)
    {
        var id = _store.SaveUnconfirmed($"{login}@example.com", login, _hasher.Hash(Password), DateTime.Now);
        _store.Confirm(id);
        return id;
    }

    private static string Id(long id) => id.ToString(CultureInfo.InvariantCulture);

    private long AddNote(long author, AccessLevel access) =>
        _notes.Add(new Note(0, Id(author), "Нотатка", "Текст", "Study", access, DateTime.Now));

    [Fact]
    public void ChangePassword_WithCorrectCurrentPassword_ChangesIt()
    {
        _auth.ChangePassword(_vlad, Password, "NewPass456", "NewPass456");

        Assert.Equal("vlad", _auth.SignIn("vlad", "NewPass456").Login);
        Assert.Throws<ValidationException>(() => _auth.SignIn("vlad", Password));
    }

    [Fact]
    public void ChangePassword_WrongCurrentPassword_Throws()
    {
        var ex = Assert.Throws<ValidationException>(() => _auth.ChangePassword(_vlad, "Wrong123", "NewPass456", "NewPass456"));

        Assert.Equal(AuthService.WrongCurrentPasswordMessage, ex.Message);
        Assert.Equal("vlad", _auth.SignIn("vlad", Password).Login);
    }

    [Fact]
    public void ChangePassword_WeakOrMismatchedNewPassword_Throws()
    {
        Assert.Throws<ValidationException>(() => _auth.ChangePassword(_vlad, Password, "short1", "short1"));
        Assert.Throws<ValidationException>(() => _auth.ChangePassword(_vlad, Password, "NewPass456", "NewPass457"));
    }

    [Fact]
    public void Delete_RemovesAccountSessionsNotesAndMedia()
    {
        var token = _auth.CreateSession(_vlad);
        var note = AddNote(_vlad, AccessLevel.Private);
        _media.Upload(Id(_vlad), false, note, "photo.jpg", new MemoryStream(new byte[10]), 10);

        _deletion.Delete(_vlad, Password);

        Assert.Null(_store.FindByLogin("vlad"));
        Assert.Null(_auth.GetUserBySession(token));
        Assert.Null(_notes.GetById(note));
        Assert.Empty(_files.Names);
        Assert.NotNull(_store.FindByLogin("liza"));
    }

    [Fact]
    public void Delete_RemovesUserFromOthersGroupNotes()
    {
        var shared = AddNote(_liza, AccessLevel.Group);
        _notes.SetMembers(shared, [Id(_vlad)]);

        _deletion.Delete(_vlad, Password);

        Assert.Empty(_notes.ListMembers(shared));
        Assert.NotNull(_notes.GetById(shared));
    }

    [Fact]
    public void Delete_WrongPassword_DeletesNothing()
    {
        var note = AddNote(_vlad, AccessLevel.Private);

        var ex = Assert.Throws<ValidationException>(() => _deletion.Delete(_vlad, "Wrong123"));

        Assert.Equal(AuthService.WrongCurrentPasswordMessage, ex.Message);
        Assert.NotNull(_store.FindByLogin("vlad"));
        Assert.NotNull(_notes.GetById(note));
    }

    [Fact]
    public void DeletedLoginAndEmail_CanBeRegisteredAgain()
    {
        _deletion.Delete(_vlad, Password);

        _auth.Register("vlad@example.com", "vlad", Password);

        Assert.NotNull(_store.FindByLogin("vlad"));
    }

    private sealed class MemoryFiles : IFileStorage
    {
        public HashSet<string> Names { get; } = [];
        public void Save(string storedName, Stream content) => Names.Add(storedName);
        public void Delete(string storedName) => Names.Remove(storedName);
    }
}

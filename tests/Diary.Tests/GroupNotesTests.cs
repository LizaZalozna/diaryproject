using Diary.Core;
using Diary.Core.Accounts;
using Diary.Core.Notes;
using Microsoft.Data.Sqlite;

namespace Diary.Tests;

/// <summary>Групові нотатки: учасники в SQLite, права доступу, розбір списку логінів.</summary>
public sealed class GroupNotesTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly NoteRepository _notes;
    private readonly AccountStore _accounts;
    private readonly NoteSharing _sharing;
    private readonly string _vlad, _liza, _nastya;

    public GroupNotesTests()
    {
        _connection.Open();
        _notes = new NoteRepository(_connection);
        _accounts = new AccountStore(_connection);
        _sharing = new NoteSharing(_accounts);
        _vlad = CreateUser("vlad");
        _liza = CreateUser("liza");
        _nastya = CreateUser("nastya");
        _accounts.SaveUnconfirmed("ghost@example.com", "ghost", "hash", DateTime.Now); // не підтвердив e-mail
    }

    public void Dispose() => _connection.Dispose();

    private string CreateUser(string login)
    {
        var id = _accounts.SaveUnconfirmed($"{login}@example.com", login, "hash", DateTime.Now);
        _accounts.Confirm(id);
        return id.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private Note AddNote(string author, AccessLevel access, string title = "Нотатка")
    {
        var note = new Note(0, author, title, "Текст", "Study", access, DateTime.Now);
        return note with { Id = _notes.Add(note) };
    }

    [Fact]
    public void SetMembers_ThenListMembers_ReturnsThemWithoutDuplicates()
    {
        var note = AddNote(_vlad, AccessLevel.Group);

        _notes.SetMembers(note.Id, [_liza, _nastya, _liza]);

        Assert.Equal([_liza, _nastya], _notes.ListMembers(note.Id));
    }

    [Fact]
    public void SetMembers_ReplacesPreviousList()
    {
        var note = AddNote(_vlad, AccessLevel.Group);
        _notes.SetMembers(note.Id, [_liza, _nastya]);

        _notes.SetMembers(note.Id, [_nastya]);

        Assert.Equal([_nastya], _notes.ListMembers(note.Id));
    }

    [Fact]
    public void ListSharedWith_ReturnsOnlyGroupNotesWhereUserIsMember()
    {
        var shared = AddNote(_vlad, AccessLevel.Group, "Спільна");
        var notShared = AddNote(_vlad, AccessLevel.Group, "Лише Насті");
        var nowPrivate = AddNote(_vlad, AccessLevel.Private, "Стала приватною");
        _notes.SetMembers(shared.Id, [_liza]);
        _notes.SetMembers(notShared.Id, [_nastya]);
        _notes.SetMembers(nowPrivate.Id, [_liza]);

        var result = _notes.ListSharedWith(_liza);

        Assert.Equal(["Спільна"], result.Select(n => n.Title));
    }

    [Fact]
    public void Delete_RemovesMembers()
    {
        var note = AddNote(_vlad, AccessLevel.Group);
        _notes.SetMembers(note.Id, [_liza]);

        _notes.Delete(note.Id);

        Assert.Empty(_notes.ListMembers(note.Id));
        Assert.Empty(_notes.ListSharedWith(_liza));
    }

    [Fact]
    public void Access_AuthorMemberAndStranger()
    {
        var note = AddNote(_vlad, AccessLevel.Group);
        string[] members = [_liza];

        Assert.True(NoteAccess.CanEdit(note, _vlad, members));
        Assert.True(NoteAccess.CanManage(note, _vlad));
        Assert.True(NoteAccess.CanView(note, _liza, members));
        Assert.True(NoteAccess.CanEdit(note, _liza, members));
        Assert.False(NoteAccess.CanManage(note, _liza));
        Assert.False(NoteAccess.CanView(note, _nastya, members));
        Assert.False(NoteAccess.CanEdit(note, _nastya, members));
    }

    [Fact]
    public void Access_MembersOfNonGroupNoteHaveNoRights()
    {
        var note = AddNote(_vlad, AccessLevel.Private);

        Assert.False(NoteAccess.CanView(note, _liza, [_liza]));
        Assert.False(NoteAccess.CanEdit(note, _liza, [_liza]));
    }

    [Fact]
    public void Access_PublicNoteIsReadOnlyForOthers()
    {
        var note = AddNote(_vlad, AccessLevel.Public);

        Assert.True(NoteAccess.CanView(note, _nastya, []));
        Assert.False(NoteAccess.CanEdit(note, _nastya, []));
    }

    [Fact]
    public void ResolveMembers_ParsesSeparatorsAtSignsAndDuplicates()
    {
        var users = _sharing.ResolveMembers(" liza, @nastya;LIZA ", _vlad);

        Assert.Equal(["liza", "nastya"], users.Select(u => u.Login));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" , ; ")]
    [InlineData(null)]
    public void ResolveMembers_Empty_Throws(string? input)
    {
        var ex = Assert.Throws<ValidationException>(() => _sharing.ResolveMembers(input, _vlad));
        Assert.Equal(NoteSharing.EmptyMessage, ex.Message);
    }

    [Theory]
    [InlineData("nobody")]
    [InlineData("ghost")]
    public void ResolveMembers_UnknownOrUnconfirmedLogin_Throws(string login)
    {
        var ex = Assert.Throws<ValidationException>(() => _sharing.ResolveMembers("liza, " + login, _vlad));
        Assert.Equal(NoteSharing.NotFoundMessage(login), ex.Message);
    }

    [Fact]
    public void ResolveMembers_Self_Throws()
    {
        var ex = Assert.Throws<ValidationException>(() => _sharing.ResolveMembers("liza, vlad", _vlad));
        Assert.Equal(NoteSharing.SelfMessage, ex.Message);
    }

    [Fact]
    public void ResolveMembers_MoreThanTen_Throws()
    {
        var input = string.Join(",", Enumerable.Range(1, NoteSharing.MaxMembers + 1).Select(i => "user" + i));

        var ex = Assert.Throws<ValidationException>(() => _sharing.ResolveMembers(input, _vlad));
        Assert.Equal(NoteSharing.TooManyMessage, ex.Message);
    }
}

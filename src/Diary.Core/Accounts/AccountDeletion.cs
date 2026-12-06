using System.Globalization;
using Diary.Core.Media;
using Diary.Core.Notes;

namespace Diary.Core.Accounts;

/// <summary>Видалення облікового запису з профілю: нотатки, їхні медіафайли, участь у групах і сам акаунт.</summary>
public sealed class AccountDeletion
{
    private readonly AuthService _auth;
    private readonly NoteRepository _notes;
    private readonly MediaService _media;

    public AccountDeletion(AuthService auth, NoteRepository notes, MediaService media)
    {
        _auth = auth;
        _notes = notes;
        _media = media;
    }

    /// <summary>Неправильний пароль — ValidationException, і нічого не видаляється.</summary>
    public void Delete(long userId, string password)
    {
        _auth.VerifyPassword(userId, password);

        var id = userId.ToString(CultureInfo.InvariantCulture);
        foreach (var note in _notes.ListByPeriod(id, DateTime.MinValue, DateTime.MaxValue))
        {
            _media.RemoveAllForNote(note.Id);
            _notes.Delete(note.Id);
        }
        _notes.RemoveMemberEverywhere(id);
        _auth.DeleteAccount(userId);
    }
}

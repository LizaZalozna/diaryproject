namespace Diary.Core.Accounts;

/// <summary>Перетворює введений автором список логінів на учасників групової нотатки.</summary>
public sealed class NoteSharing
{
    public const int MaxMembers = 10;
    public const string EmptyMessage = "Enter who to share the note with";
    public const string SelfMessage = "You can't share a note with yourself";
    public static readonly string TooManyMessage = $"A group note can be shared with at most {MaxMembers} users";

    private static readonly char[] Separators = [',', ';', ' ', '\n', '\t'];
    private readonly AccountStore _accounts;

    public NoteSharing(AccountStore accounts) => _accounts = accounts;

    public static string NotFoundMessage(string login) => $"User \u201c{login}\u201d not found";

    /// <summary>"liza, @nastya" → користувачі; повтори ігноруються.</summary>
    public IReadOnlyList<User> ResolveMembers(string? input, string authorId)
    {
        var logins = (input ?? string.Empty)
            .Split(Separators, StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.TrimStart('@'))
            .Where(l => l.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (logins.Count == 0)
            throw new ValidationException(EmptyMessage);
        if (logins.Count > MaxMembers)
            throw new ValidationException(TooManyMessage);

        var users = new List<User>();
        foreach (var login in logins)
        {
            var found = _accounts.FindByLogin(login);
            if (found is null || !found.Confirmed)
                throw new ValidationException(NotFoundMessage(login));
            if (found.User.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) == authorId)
                throw new ValidationException(SelfMessage);
            users.Add(found.User);
        }
        return users;
    }
}

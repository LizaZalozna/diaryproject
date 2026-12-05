using System.Globalization;
using Diary.Core.Accounts;

namespace Diary.Web.Services;

/// <summary>Логіни авторів і учасників нотаток за id користувача (з кешем на сесію).</summary>
public sealed class UserNames
{
    private const string Unknown = "unknown";

    private readonly AccountStore _accounts;
    private readonly Dictionary<string, string> _cache = new();

    public UserNames(AccountStore accounts) => _accounts = accounts;

    public string LoginOf(string userId)
    {
        if (_cache.TryGetValue(userId, out var login))
            return login;
        var isNumericId = long.TryParse(userId, NumberStyles.None, CultureInfo.InvariantCulture, out var id);
        login = isNumericId ? _accounts.FindById(id)?.User.Login ?? Unknown : Unknown;
        _cache[userId] = login;
        return login;
    }
}

using Diary.Core.Accounts;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;

namespace Diary.Web.Services;

/// <summary>
/// Зберігає сесійний токен у зашифрованому localStorage браузера, тож вхід переживає перезавантаження сторінки.
/// </summary>
public sealed class AuthSession
{
    private const string TokenKey = "diary.session";

    private readonly ProtectedLocalStorage _storage;
    private readonly AuthService _auth;
    private readonly CurrentUser _user;

    public AuthSession(ProtectedLocalStorage storage, AuthService auth, CurrentUser user)
    {
        _storage = storage;
        _auth = auth;
        _user = user;
    }

    public bool IsRestored { get; private set; }

    public async Task RestoreAsync()
    {
        if (IsRestored) return;
        try
        {
            var stored = await _storage.GetAsync<string>(TokenKey);
            if (stored.Success && stored.Value is { } token)
                _user.Set(_auth.GetUserBySession(token));
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            // Токен зашифровано іншим ключем (наприклад, після перевстановлення) — просто вважаємо, що входу немає.
            await _storage.DeleteAsync(TokenKey);
        }
        IsRestored = true;
    }

    public async Task SignInAsync(User user)
    {
        var token = _auth.CreateSession(user.Id);
        await _storage.SetAsync(TokenKey, token);
        _user.Set(user);
    }

    public async Task SignOutAsync()
    {
        var stored = await _storage.GetAsync<string>(TokenKey);
        if (stored.Success && stored.Value is { } token)
            _auth.EndSession(token);
        await _storage.DeleteAsync(TokenKey);
        _user.Set(null);
    }

    public void SetPremium(bool isPremium)
    {
        if (_user.Account is not { } account) return;
        _auth.SetPremium(account.Id, isPremium);
        _user.Set(account with { IsPremium = isPremium });
    }
}

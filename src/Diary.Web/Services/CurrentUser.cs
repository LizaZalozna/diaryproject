using Diary.Core.Accounts;

namespace Diary.Web.Services;

/// <summary>Користувач поточної сесії (Blazor circuit). Заповнює AuthSession після входу або відновлення сесії.</summary>
public sealed class CurrentUser
{
    public User? Account { get; private set; }

    public string? UserId => Account?.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
    public string? DisplayName => Account?.Login;
    public string? Email => Account?.Email;
    public bool IsPremium => Account?.IsPremium ?? false;
    public bool IsSignedIn => Account is not null;

    public event Action? Changed;

    public void Set(User? account)
    {
        Account = account;
        Changed?.Invoke();
    }
}

namespace Diary.Web.Services;

/// <summary>
/// Користувач поточної сесії (Blazor circuit).
/// Тимчасова реалізація без пароля — її замінить справжня автентифікація (реєстрація, код підтвердження, вхід).
/// </summary>
public sealed class CurrentUser
{
    public string? UserId { get; private set; }
    public string? DisplayName { get; private set; }
    public bool IsPremium { get; set; }

    public bool IsSignedIn => UserId is not null;

    public event Action? Changed;

    public void SignIn(string userId, string displayName)
    {
        UserId = userId;
        DisplayName = displayName;
        Changed?.Invoke();
    }

    public void SignOut()
    {
        UserId = null;
        DisplayName = null;
        IsPremium = false;
        Changed?.Invoke();
    }
}

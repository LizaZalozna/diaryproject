namespace Diary.Core.Accounts;

/// <summary>Обліковий запис адміністратора (модератора). Створюється під час запуску, якщо його ще немає.</summary>
public sealed class AdminAccount
{
    public AdminAccount(string login) => Login = login;

    public string Login { get; }

    public bool IsAdmin(User? user) =>
        user is not null && string.Equals(user.Login, Login, StringComparison.OrdinalIgnoreCase);

    /// <summary>Створює підтверджений обліковий запис адміністратора, якщо логін ще вільний.</summary>
    public void EnsureCreated(AccountStore store, PasswordHasher hasher, string email, string password)
    {
        if (store.FindByLogin(Login) is not null) return;
        var id = store.SaveUnconfirmed(email, Login, hasher.Hash(password), DateTime.UtcNow);
        store.Confirm(id);
    }
}

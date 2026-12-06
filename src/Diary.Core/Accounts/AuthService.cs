using System.Security.Cryptography;

namespace Diary.Core.Accounts;

/// <summary>
/// Пакет «Автентифікація»: реєстрація з підтвердженням e-mail кодом (SCRUM-14), вхід (SCRUM-16),
/// відновлення пароля (SCRUM-17) і сесійні токени (компонент «Менеджер токенів»).
/// </summary>
public sealed class AuthService
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(30);

    public const string EmailTakenMessage = "Цей e-mail вже зайнятий";
    public const string LoginTakenMessage = "Цей логін вже зайнятий";
    public const string WrongCodeMessage = "Невірний код підтвердження";
    public const string ExpiredCodeMessage = "Час дії коду вичерпано";
    public const string WrongCredentialsMessage = "Ви невірно ввели пароль або пошту/нікнейм";
    public const string UnknownEmailMessage = "Користувача з такою поштою не знайдено";
    public const string WrongCurrentPasswordMessage = "Поточний пароль невірний";

    private readonly AccountStore _store;
    private readonly CredentialsValidator _validator;
    private readonly PasswordHasher _hasher;
    private readonly IMailSender _mail;
    private readonly Func<DateTime> _utcNow;
    private readonly Func<string> _newCode;

    /// <param name="newCode">Генератор кодів підтвердження; за замовчуванням — випадкові 6 цифр.</param>
    public AuthService(AccountStore store, CredentialsValidator validator, PasswordHasher hasher,
        IMailSender mail, Func<DateTime>? utcNow = null, Func<string>? newCode = null)
    {
        _store = store;
        _validator = validator;
        _hasher = hasher;
        _mail = mail;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
        _newCode = newCode ?? (() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6"));
    }

    public void Register(string email, string login, string password)
    {
        _validator.ValidateEmail(email);
        _validator.ValidateLogin(login);
        _validator.ValidatePassword(password);
        email = email.Trim();
        login = login.Trim();

        if (_store.FindByEmail(email) is { Confirmed: true })
            throw new ValidationException(EmailTakenMessage);
        if (_store.FindByLogin(login) is { Confirmed: true })
            throw new ValidationException(LoginTakenMessage);

        _store.SaveUnconfirmed(email, login, _hasher.Hash(password), _utcNow());
        IssueCode(email, CodePurpose.Registration);
    }

    public User ConfirmRegistration(string email, string code)
    {
        CheckCode(email, CodePurpose.Registration, code);
        var stored = _store.FindByEmail(email.Trim()) ?? throw new ValidationException(UnknownEmailMessage);
        _store.Confirm(stored.User.Id);
        _store.DeleteCode(email.Trim(), CodePurpose.Registration);
        return stored.User;
    }

    public void ResendCode(string email, CodePurpose purpose)
    {
        if (_store.FindByEmail(email.Trim()) is null)
            throw new ValidationException(UnknownEmailMessage);
        IssueCode(email.Trim(), purpose);
    }

    public DateTime? CodeExpiresAt(string email, CodePurpose purpose) =>
        _store.FindCode(email.Trim(), purpose)?.ExpiresAt;

    public User SignIn(string loginOrEmail, string password)
    {
        var key = loginOrEmail?.Trim() ?? string.Empty;
        var stored = key.Contains('@') ? _store.FindByEmail(key) : _store.FindByLogin(key);
        if (stored is null || !stored.Confirmed || !_hasher.Verify(password ?? string.Empty, stored.PasswordHash))
            throw new ValidationException(WrongCredentialsMessage);
        return stored.User;
    }

    public void RequestPasswordReset(string email)
    {
        _validator.ValidateEmail(email);
        if (_store.FindByEmail(email.Trim()) is not { Confirmed: true })
            throw new ValidationException(UnknownEmailMessage);
        IssueCode(email.Trim(), CodePurpose.PasswordReset);
    }

    public void CheckResetCode(string email, string code) => CheckCode(email, CodePurpose.PasswordReset, code);

    public void ResetPassword(string email, string code, string newPassword, string confirmation)
    {
        CheckCode(email, CodePurpose.PasswordReset, code);
        _validator.ValidatePassword(newPassword);
        _validator.ValidatePasswordConfirmation(newPassword, confirmation);
        var stored = _store.FindByEmail(email.Trim()) ?? throw new ValidationException(UnknownEmailMessage);
        _store.SetPasswordHash(stored.User.Id, _hasher.Hash(newPassword));
        _store.DeleteCode(email.Trim(), CodePurpose.PasswordReset);
    }

    /// <summary>Зміна пароля з профілю: потрібен поточний пароль.</summary>
    public void ChangePassword(long userId, string currentPassword, string newPassword, string confirmation)
    {
        VerifyPassword(userId, currentPassword);
        _validator.ValidatePassword(newPassword);
        _validator.ValidatePasswordConfirmation(newPassword, confirmation);
        _store.SetPasswordHash(userId, _hasher.Hash(newPassword));
    }

    /// <summary>Перевіряє пароль користувача перед чутливою дією (зміна пароля, видалення акаунта).</summary>
    public void VerifyPassword(long userId, string password)
    {
        var stored = _store.FindById(userId);
        if (stored is null || !_hasher.Verify(password ?? string.Empty, stored.PasswordHash))
            throw new ValidationException(WrongCurrentPasswordMessage);
    }

    /// <summary>Видаляє обліковий запис разом із сесіями й кодами (нотатки видаляє AccountDeletion).</summary>
    public void DeleteAccount(long userId) => _store.DeleteUser(userId);

    public string CreateSession(long userId)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _store.SaveSession(token, userId, _utcNow() + SessionLifetime);
        return token;
    }

    public User? GetUserBySession(string token)
    {
        if (string.IsNullOrEmpty(token) || _store.FindSession(token) is not { } session)
            return null;
        if (session.ExpiresAt <= _utcNow())
        {
            _store.DeleteSession(token);
            return null;
        }
        return _store.FindById(session.UserId)?.User;
    }

    public void EndSession(string token) => _store.DeleteSession(token);

    public void SetPremium(long userId, bool isPremium) => _store.SetPremium(userId, isPremium);

    private void IssueCode(string email, CodePurpose purpose)
    {
        var code = _newCode();
        _store.SaveCode(email, purpose, code, _utcNow() + CodeLifetime);
        var subject = purpose == CodePurpose.Registration ? "Підтвердження реєстрації" : "Відновлення пароля";
        _mail.Send(email, subject, $"Ваш код підтвердження: {code}. Код дійсний 15 хвилин.");
    }

    private void CheckCode(string email, CodePurpose purpose, string code)
    {
        _validator.ValidateConfirmationCode(code);
        var stored = _store.FindCode((email ?? string.Empty).Trim(), purpose)
                     ?? throw new ValidationException(WrongCodeMessage);
        if (stored.ExpiresAt <= _utcNow())
            throw new ValidationException(ExpiredCodeMessage);
        if (!CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.ASCII.GetBytes(stored.Code), System.Text.Encoding.ASCII.GetBytes(code)))
            throw new ValidationException(WrongCodeMessage);
    }
}

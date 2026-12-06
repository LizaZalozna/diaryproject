using System.Text.RegularExpressions;

namespace Diary.Core.Accounts;

/// <summary>Валідація даних реєстрації та підтвердження (SCRUM-14, SCRUM-17).</summary>
public sealed partial class CredentialsValidator
{
    public const int PasswordMinLength = 8;
    public const int PasswordMaxLength = 64;
    public const int CodeLength = 6;
    public const int LoginMinLength = 3;
    public const int LoginMaxLength = 30;

    public void ValidatePassword(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < PasswordMinLength)
            throw new ValidationException($"Password must be at least {PasswordMinLength} characters");
        if (password.Length > PasswordMaxLength)
            throw new ValidationException($"Password must be at most {PasswordMaxLength} characters");
        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            throw new ValidationException("Password must contain a letter and a digit");
    }

    /// <summary>Повтор пароля на формі створення нового пароля (SCRUM-17).</summary>
    public void ValidatePasswordConfirmation(string? password, string? confirmation)
    {
        if (!string.Equals(password, confirmation, StringComparison.Ordinal))
            throw new ValidationException("Passwords don't match");
    }

    /// <summary>Логін: 3–30 символів, літери, цифри або «_».</summary>
    public void ValidateLogin(string? login)
    {
        var value = login?.Trim() ?? string.Empty;
        if (value.Length < LoginMinLength || value.Length > LoginMaxLength
            || !value.All(c => char.IsLetterOrDigit(c) || c == '_'))
            throw new ValidationException($"Login must be {LoginMinLength}–{LoginMaxLength} characters (letters, digits, _)");
    }

    public void ValidateEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || !EmailPattern().IsMatch(email.Trim()))
            throw new ValidationException("Enter a valid email address");
    }

    /// <summary>Код підтвердження з листа — рівно 6 цифр.</summary>
    public void ValidateConfirmationCode(string? code)
    {
        if (code is null || code.Length != CodeLength || !code.All(char.IsAsciiDigit))
            throw new ValidationException($"Code must be {CodeLength} digits");
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailPattern();
}

using Diary.Core;
using Diary.Core.Accounts;

namespace Diary.Tests;

public class CredentialsValidatorTests
{
    private readonly CredentialsValidator _validator = new();

    [Theory]
    [InlineData("Qwerty12")]                                                          // 8 символів — нижня межа
    [InlineData("пароль2026")]                                                        // кирилиця
    [InlineData("a1234567890123456789012345678901234567890123456789012345678901bc")] // 64 символи — верхня межа
    public void ValidatePassword_ValidPassword_DoesNotThrow(string password)
    {
        var ex = Record.Exception(() => _validator.ValidatePassword(password));

        Assert.Null(ex);
    }

    [Theory]
    [InlineData(null, "Password must be at least 8 characters")]
    [InlineData("", "Password must be at least 8 characters")]
    [InlineData("Qwerty1", "Password must be at least 8 characters")]                                                              // 7 символів
    [InlineData("a12345678901234567890123456789012345678901234567890123456789012bc", "Password must be at most 64 characters")] // 65 символів
    [InlineData("abcdefgh", "Password must contain a letter and a digit")]
    [InlineData("12345678", "Password must contain a letter and a digit")]
    public void ValidatePassword_InvalidPassword_ThrowsWithMessage(string? password, string expectedMessage)
    {
        var ex = Assert.Throws<ValidationException>(() => _validator.ValidatePassword(password));

        Assert.Equal(expectedMessage, ex.Message);
    }

    [Fact]
    public void ValidatePasswordConfirmation_SameValues_DoesNotThrow()
    {
        var ex = Record.Exception(() => _validator.ValidatePasswordConfirmation("Qwerty123", "Qwerty123"));

        Assert.Null(ex);
    }

    [Theory]
    [InlineData("Qwerty123", "Qwerty124")]
    [InlineData("Qwerty123", "qwerty123")] // регістр враховується
    [InlineData("Qwerty123", null)]
    public void ValidatePasswordConfirmation_DifferentValues_ThrowsWithMessage(string? password, string? confirmation)
    {
        var ex = Assert.Throws<ValidationException>(() => _validator.ValidatePasswordConfirmation(password, confirmation));

        Assert.Equal("Passwords don't match", ex.Message);
    }

    [Theory]
    [InlineData("user@example.com")]
    [InlineData("  student@univ.edu.ua  ")]
    public void ValidateEmail_ValidEmail_DoesNotThrow(string email)
    {
        var ex = Record.Exception(() => _validator.ValidateEmail(email));

        Assert.Null(ex);
    }

    [Theory]
    [InlineData("")]
    [InlineData("user@")]
    [InlineData("user.example.com")]
    [InlineData("us er@example.com")]
    public void ValidateEmail_InvalidEmail_Throws(string email)
    {
        Assert.Throws<ValidationException>(() => _validator.ValidateEmail(email));
    }

    [Fact]
    public void ValidateConfirmationCode_SixDigits_DoesNotThrow()
    {
        var ex = Record.Exception(() => _validator.ValidateConfirmationCode("048213"));

        Assert.Null(ex);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12a456")]
    [InlineData("１２３４５６")] // повноширинні цифри — не ASCII
    public void ValidateConfirmationCode_InvalidCode_ThrowsWithMessage(string? code)
    {
        var ex = Assert.Throws<ValidationException>(() => _validator.ValidateConfirmationCode(code));

        Assert.Equal("Code must be 6 digits", ex.Message);
    }

    [Theory]
    [InlineData("vlad")]
    [InlineData("abc")]
    [InlineData("user_2026")]
    [InlineData("Влад_К")]
    public void ValidateLogin_ValidLogin_DoesNotThrow(string login)
    {
        var ex = Record.Exception(() => _validator.ValidateLogin(login));

        Assert.Null(ex);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("ab")]
    [InlineData("a234567890123456789012345678901")] // 31 символ
    [InlineData("with space")]
    [InlineData("mail@x")]
    public void ValidateLogin_InvalidLogin_Throws(string? login)
    {
        Assert.Throws<ValidationException>(() => _validator.ValidateLogin(login));
    }
}

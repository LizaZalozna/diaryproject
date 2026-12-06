using System.Text.RegularExpressions;
using Diary.Core;
using Diary.Core.Accounts;
using Microsoft.Data.Sqlite;

namespace Diary.Tests;

/// <summary>Інтеграційні тести AuthService: SQLite у пам'яті, фейкова пошта, керований годинник.</summary>
public sealed partial class AuthServiceTests : IDisposable
{
    private const string Email = "vlad@example.com";
    private const string Login = "vlad";
    private const string Password = "Qwerty123";

    private sealed class FakeMail : IMailSender
    {
        public List<(string Email, string Body)> Sent { get; } = [];
        public void Send(string email, string subject, string body) => Sent.Add((email, body));
    }

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly FakeMail _mail = new();
    private DateTime _now = new(2026, 11, 29, 12, 0, 0);
    private readonly AuthService _auth;

    public AuthServiceTests()
    {
        _connection.Open();
        _auth = new AuthService(new AccountStore(_connection), new CredentialsValidator(), new PasswordHasher(), _mail, () => _now);
    }

    public void Dispose() => _connection.Dispose();

    private string LastCode() => CodeRegex().Match(_mail.Sent[^1].Body).Value;

    private User RegisterConfirmed()
    {
        _auth.Register(Email, Login, Password);
        return _auth.ConfirmRegistration(Email, LastCode());
    }

    [Fact]
    public void Register_ValidData_SendsSixDigitCodeToEmail()
    {
        _auth.Register(Email, Login, Password);

        var mail = Assert.Single(_mail.Sent);
        Assert.Equal(Email, mail.Email);
        Assert.Matches(@"^\d{6}$", LastCode());
    }

    [Fact]
    public void ConfirmRegistration_CorrectCode_CreatesAccountThatCanSignIn()
    {
        var user = RegisterConfirmed();

        var signedIn = _auth.SignIn(Login, Password);

        Assert.Equal(user.Id, signedIn.Id);
    }

    [Fact]
    public void SignIn_BeforeConfirmation_IsRejected()
    {
        _auth.Register(Email, Login, Password);

        var ex = Assert.Throws<ValidationException>(() => _auth.SignIn(Login, Password));
        Assert.Equal(AuthService.WrongCredentialsMessage, ex.Message);
    }

    [Fact]
    public void ConfirmRegistration_WrongCode_ThrowsWrongCodeMessage()
    {
        _auth.Register(Email, Login, Password);
        var wrong = LastCode() == "000000" ? "111111" : "000000";

        var ex = Assert.Throws<ValidationException>(() => _auth.ConfirmRegistration(Email, wrong));
        Assert.Equal(AuthService.WrongCodeMessage, ex.Message);
    }

    [Fact]
    public void ConfirmRegistration_AfterFifteenMinutes_ThrowsExpiredMessage()
    {
        _auth.Register(Email, Login, Password);
        var code = LastCode();
        _now += AuthService.CodeLifetime;

        var ex = Assert.Throws<ValidationException>(() => _auth.ConfirmRegistration(Email, code));
        Assert.Equal(AuthService.ExpiredCodeMessage, ex.Message);
    }

    [Fact]
    public void ResendCode_AfterExpiry_NewCodeWorks()
    {
        _auth.Register(Email, Login, Password);
        _now += AuthService.CodeLifetime;

        _auth.ResendCode(Email, CodePurpose.Registration);
        var user = _auth.ConfirmRegistration(Email, LastCode());

        Assert.Equal(Login, user.Login);
    }

    [Theory]
    [InlineData("VLAD@example.com", "other", AuthService.EmailTakenMessage)]
    [InlineData("other@example.com", "Vlad", AuthService.LoginTakenMessage)]
    public void Register_TakenEmailOrLogin_IsRejectedIgnoringCase(string email, string login, string expected)
    {
        RegisterConfirmed();

        var ex = Assert.Throws<ValidationException>(() => _auth.Register(email, login, Password));
        Assert.Equal(expected, ex.Message);
    }

    [Theory]
    [InlineData("vlad", "Qwerty124")]
    [InlineData("nobody", "Qwerty123")]
    [InlineData("vlad@example.com", "wrong1234")]
    public void SignIn_WrongCredentials_ThrowsSameMessage(string loginOrEmail, string password)
    {
        RegisterConfirmed();

        var ex = Assert.Throws<ValidationException>(() => _auth.SignIn(loginOrEmail, password));
        Assert.Equal(AuthService.WrongCredentialsMessage, ex.Message);
    }

    [Fact]
    public void SignIn_ByEmail_Works()
    {
        var user = RegisterConfirmed();

        Assert.Equal(user.Id, _auth.SignIn(Email, Password).Id);
    }

    [Fact]
    public void ResetPassword_WithCode_ChangesPassword()
    {
        RegisterConfirmed();
        _auth.RequestPasswordReset(Email);

        _auth.ResetPassword(Email, LastCode(), "NewPass456", "NewPass456");

        Assert.Throws<ValidationException>(() => _auth.SignIn(Login, Password));
        Assert.Equal(Login, _auth.SignIn(Login, "NewPass456").Login);
    }

    [Fact]
    public void ResetPassword_DifferentConfirmation_ThrowsMismatch()
    {
        RegisterConfirmed();
        _auth.RequestPasswordReset(Email);

        var ex = Assert.Throws<ValidationException>(
            () => _auth.ResetPassword(Email, LastCode(), "NewPass456", "NewPass457"));
        Assert.Equal("Passwords don't match", ex.Message);
    }

    [Fact]
    public void RequestPasswordReset_UnknownEmail_Throws()
    {
        var ex = Assert.Throws<ValidationException>(() => _auth.RequestPasswordReset("ghost@example.com"));
        Assert.Equal(AuthService.UnknownEmailMessage, ex.Message);
    }

    [Fact]
    public void Session_CreatedToken_ReturnsUserUntilEndedOrExpired()
    {
        var user = RegisterConfirmed();
        var token = _auth.CreateSession(user.Id);
        var second = _auth.CreateSession(user.Id);

        Assert.Equal(user.Id, _auth.GetUserBySession(token)?.Id);

        _auth.EndSession(token);
        Assert.Null(_auth.GetUserBySession(token));

        _now += AuthService.SessionLifetime;
        Assert.Null(_auth.GetUserBySession(second));
    }

    [Fact]
    public void SetPremium_IsStoredOnUser()
    {
        var user = RegisterConfirmed();

        _auth.SetPremium(user.Id, true);

        Assert.True(_auth.SignIn(Login, Password).IsPremium);
    }

    [GeneratedRegex(@"\d{6}")]
    private static partial Regex CodeRegex();

    [Fact]
    public void CustomCodeGenerator_IsUsedForConfirmationCode()
    {
        var auth = new AuthService(new AccountStore(_connection), new CredentialsValidator(), new PasswordHasher(),
            _mail, () => _now, () => "474747");

        auth.Register("demo@example.com", "demo", "Qwerty123");
        var user = auth.ConfirmRegistration("demo@example.com", "474747");

        Assert.Contains("474747", _mail.Sent[^1].Body);
        Assert.Equal("demo", user.Login);
    }
}

using Diary.Core.Accounts;

namespace Diary.Tests;

public class PasswordHasherTests
{
    private readonly PasswordHasher _hasher = new();

    [Fact]
    public void Hash_SamePasswordTwice_GivesDifferentHashes()
    {
        var first = _hasher.Hash("Qwerty123");
        var second = _hasher.Hash("Qwerty123");

        Assert.NotEqual(first, second); // різна сіль
        Assert.DoesNotContain("Qwerty123", first);
    }

    [Fact]
    public void Verify_CorrectPassword_ReturnsTrue()
    {
        var hash = _hasher.Hash("Qwerty123");

        Assert.True(_hasher.Verify("Qwerty123", hash));
    }

    [Theory]
    [InlineData("qwerty123")]
    [InlineData("Qwerty124")]
    [InlineData("")]
    public void Verify_WrongPassword_ReturnsFalse(string attempt)
    {
        var hash = _hasher.Hash("Qwerty123");

        Assert.False(_hasher.Verify(attempt, hash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("plain-text")]
    [InlineData("pbkdf2$abc$###$###")]
    public void Verify_MalformedStoredHash_ReturnsFalse(string stored)
    {
        Assert.False(_hasher.Verify("Qwerty123", stored));
    }
}

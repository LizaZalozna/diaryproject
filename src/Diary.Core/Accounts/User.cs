namespace Diary.Core.Accounts;

public sealed record User(long Id, string Email, string Login, bool IsPremium, DateTime CreatedAt);

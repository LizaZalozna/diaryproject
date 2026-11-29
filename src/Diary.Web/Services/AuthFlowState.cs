namespace Diary.Web.Services;

/// <summary>Проміжні дані між екранами реєстрації та відновлення пароля.</summary>
public sealed class AuthFlowState
{
    public string? PendingEmail { get; set; }
    public string? ResetEmail { get; set; }
    public string? ResetCode { get; set; }
}

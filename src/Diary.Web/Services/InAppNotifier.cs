using Diary.Core.Storage;

namespace Diary.Web.Services;

/// <summary>
/// Реалізація INotifier для демо: замість листа через поштовий сервіс («Інтеграції»)
/// повідомлення показується в інтерфейсі й пишеться в лог.
/// </summary>
public sealed class InAppNotifier : INotifier
{
    private readonly ILogger<InAppNotifier> _logger;

    public InAppNotifier(ILogger<InAppNotifier> logger) => _logger = logger;

    public string? LastMessage { get; private set; }

    public event Action? Changed;

    public void Send(string userId, string message)
    {
        _logger.LogInformation("Notification for {UserId}: {Message}", userId, message);
        LastMessage = message;
        Changed?.Invoke();
    }

    public void Dismiss()
    {
        LastMessage = null;
        Changed?.Invoke();
    }
}

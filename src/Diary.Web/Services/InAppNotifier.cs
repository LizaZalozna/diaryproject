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
        _ = HideLaterAsync(message);
    }

    // Повідомлення зникає саме через кілька секунд, якщо його не закрили раніше.
    private async Task HideLaterAsync(string message)
    {
        await Task.Delay(TimeSpan.FromSeconds(3));
        if (LastMessage == message)
            Dismiss();
    }

    public void Dismiss()
    {
        LastMessage = null;
        Changed?.Invoke();
    }
}

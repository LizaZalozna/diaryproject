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

    /// <summary>Повідомлення про помилку (наприклад, валідації форми) — показується червоним і довше.</summary>
    public bool IsError { get; private set; }

    public event Action? Changed;

    public void Send(string userId, string message)
    {
        _logger.LogInformation("Notification for {UserId}: {Message}", userId, message);
        Show(message, isError: false);
    }

    /// <summary>
    /// Помилки форм показуються тут, а не в розмітці форми: плашка поверх екрана
    /// не змінює висоту сторінки й не зсуває кнопки.
    /// </summary>
    public void ShowError(string message) => Show(message, isError: true);

    private void Show(string message, bool isError)
    {
        LastMessage = message;
        IsError = isError;
        Changed?.Invoke();
        _ = HideLaterAsync(message, isError ? ErrorDuration : MessageDuration);
    }

    private static readonly TimeSpan MessageDuration = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ErrorDuration = TimeSpan.FromSeconds(5);

    // Повідомлення зникає саме через кілька секунд, якщо його не закрили раніше.
    private async Task HideLaterAsync(string message, TimeSpan delay)
    {
        await Task.Delay(delay);
        if (LastMessage == message)
            Dismiss();
    }

    public void Dismiss()
    {
        LastMessage = null;
        Changed?.Invoke();
    }
}

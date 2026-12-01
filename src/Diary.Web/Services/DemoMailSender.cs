using Diary.Core.Accounts;

namespace Diary.Web.Services;

/// <summary>
/// Демо-реалізація IMailSender: справжньої пошти немає, лист лише пишеться в лог.
/// Код підтвердження в демо фіксований — див. Auth:DemoCode в appsettings.json.
/// </summary>
public sealed class DemoMailSender : IMailSender
{
    private readonly ILogger<DemoMailSender> _logger;

    public DemoMailSender(ILogger<DemoMailSender> logger) => _logger = logger;

    public void Send(string email, string subject, string body) =>
        _logger.LogInformation("Mail to {Email}: {Subject} — {Body}", email, subject, body);
}

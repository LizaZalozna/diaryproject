using System.Collections.Concurrent;
using Diary.Core.Accounts;

namespace Diary.Web.Services;

/// <summary>
/// Демо-реалізація IMailSender: замість поштового сервісу лист зберігається в «демо-скриньці»
/// і показується на екрані введення коду (і пишеться в лог).
/// </summary>
public sealed class DemoMailSender : IMailSender
{
    private readonly ConcurrentDictionary<string, string> _lastBody = new(StringComparer.OrdinalIgnoreCase);
    private readonly ILogger<DemoMailSender> _logger;

    public DemoMailSender(ILogger<DemoMailSender> logger) => _logger = logger;

    public void Send(string email, string subject, string body)
    {
        _logger.LogInformation("Mail to {Email}: {Subject} — {Body}", email, subject, body);
        _lastBody[email] = body;
    }

    public string? LastMessageFor(string email) =>
        _lastBody.TryGetValue(email.Trim(), out var body) ? body : null;
}

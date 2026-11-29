namespace Diary.Core.Accounts;

/// <summary>Надсилання листів (у застосунку — пакет «Інтеграції» → поштовий сервіс).</summary>
public interface IMailSender
{
    void Send(string email, string subject, string body);
}

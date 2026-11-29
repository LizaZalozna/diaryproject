namespace Diary.Core.Media;

/// <summary>Файлове сховище медіа (пакет «Інтеграції»). У демо — локальна папка, у продакшені — хмарне сховище.</summary>
public interface IFileStorage
{
    void Save(string storedName, Stream content);
    void Delete(string storedName);
}

using System.Text.RegularExpressions;
using Diary.Core.Media;

namespace Diary.Web.Services;

/// <summary>Демо-реалізація IFileStorage: файли лежать у App_Data/media.</summary>
public sealed partial class LocalFileStorage : IFileStorage
{
    private readonly string _root;

    public LocalFileStorage(string root)
    {
        _root = root;
        Directory.CreateDirectory(_root);
    }

    public void Save(string storedName, Stream content)
    {
        using var target = File.Create(PathFor(storedName));
        content.CopyTo(target);
    }

    public void Delete(string storedName) => File.Delete(PathFor(storedName));

    /// <summary>Повний шлях до файлу або null, якщо ім'я некоректне чи файлу немає.</summary>
    public string? Find(string storedName)
    {
        if (!StoredNamePattern().IsMatch(storedName)) return null;
        var path = PathFor(storedName);
        return File.Exists(path) ? path : null;
    }

    // Лише імена, які генерує MediaService (guid + розширення), — без шляхів на кшталт "../".
    private string PathFor(string storedName) =>
        StoredNamePattern().IsMatch(storedName)
            ? Path.Combine(_root, storedName)
            : throw new ArgumentException("Некоректне ім'я файлу", nameof(storedName));

    [GeneratedRegex("^[0-9a-f]{32}\\.[a-z0-9]{2,4}$")]
    private static partial Regex StoredNamePattern();
}

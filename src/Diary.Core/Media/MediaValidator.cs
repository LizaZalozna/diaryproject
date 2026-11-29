namespace Diary.Core.Media;

/// <summary>Перевірка типу й розміру медіафайлу перед завантаженням.</summary>
public sealed class MediaValidator
{
    public const long MaxFileBytes = 20L * 1024 * 1024; // 20 МБ

    private static readonly Dictionary<string, (MediaKind Kind, string ContentType)> Types =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = (MediaKind.Photo, "image/jpeg"),
            [".jpeg"] = (MediaKind.Photo, "image/jpeg"),
            [".png"] = (MediaKind.Photo, "image/png"),
            [".gif"] = (MediaKind.Photo, "image/gif"),
            [".webp"] = (MediaKind.Photo, "image/webp"),
            [".mp4"] = (MediaKind.Video, "video/mp4"),
            [".webm"] = (MediaKind.Video, "video/webm"),
            [".mp3"] = (MediaKind.Audio, "audio/mpeg"),
            [".wav"] = (MediaKind.Audio, "audio/wav"),
            [".ogg"] = (MediaKind.Audio, "audio/ogg"),
            [".m4a"] = (MediaKind.Audio, "audio/mp4"),
        };

    /// <summary>Повертає вид медіа за розширенням; непідтримуваний тип, порожній або завеликий файл — ValidationException.</summary>
    public MediaKind Validate(string? fileName, long sizeBytes)
    {
        var extension = Path.GetExtension(fileName ?? string.Empty);
        if (!Types.TryGetValue(extension, out var type))
            throw new ValidationException("Цей тип файлу не підтримується");
        if (sizeBytes <= 0)
            throw new ValidationException("Файл порожній");
        if (sizeBytes > MaxFileBytes)
            throw new ValidationException("Файл має бути не більшим за 20 МБ");
        return type.Kind;
    }

    /// <summary>MIME-тип для віддачі файлу браузеру.</summary>
    public static string ContentTypeFor(string fileName) =>
        Types.TryGetValue(Path.GetExtension(fileName), out var type) ? type.ContentType : "application/octet-stream";
}

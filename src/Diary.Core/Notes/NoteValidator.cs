namespace Diary.Core.Notes;

/// <summary>Валідація полів нотатки (SCRUM-7, SCRUM-24).</summary>
public sealed class NoteValidator
{
    public const int TitleMaxLength = 100;
    public const int TextMaxLength = 5000;

    /// <summary>Категорії, які пропонує форма створення нотатки.</summary>
    public static readonly IReadOnlyList<string> Categories = ["Personal", "Study", "Work", "Ideas"];

    /// <summary>Повертає назву без пробілів на краях.</summary>
    public string ValidateTitle(string? title)
    {
        var trimmed = title?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
            throw new ValidationException("Enter a note title");
        if (trimmed.Length > TitleMaxLength)
            throw new ValidationException($"Title must be at most {TitleMaxLength} characters");
        return trimmed;
    }

    /// <summary>Текст обов'язковий.</summary>
    public string ValidateText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ValidationException("Enter the note text");
        var value = text;
        if (value.Length > TextMaxLength)
            throw new ValidationException($"Text must be at most {TextMaxLength} characters");
        return value;
    }

    /// <summary>Категорія обов'язкова й має бути зі списку; повертає назву у написанні зі списку.</summary>
    public string ValidateCategory(string? category)
    {
        var match = Categories.FirstOrDefault(c => string.Equals(c, category?.Trim(), StringComparison.OrdinalIgnoreCase));
        return match ?? throw new ValidationException("Choose a category");
    }

    /// <summary>Group notes require Premium.</summary>
    public void ValidateAccess(AccessLevel access, bool isPremium)
    {
        if (!Enum.IsDefined(access))
            throw new ValidationException("Choose an access type");
        if (access == AccessLevel.Group && !isPremium)
            throw new ValidationException("Group notes require Premium");
    }
}

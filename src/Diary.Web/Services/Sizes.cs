using System.Globalization;

namespace Diary.Web.Services;

public static class Sizes
{
    /// <summary>1536 → "1.5 KB", 5242880 → "5 MB".</summary>
    public static string Format(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB"];
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return value.ToString(unit == 0 ? "0" : "0.#", CultureInfo.InvariantCulture) + " " + units[unit];
    }
}

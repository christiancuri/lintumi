namespace Lintumi.Desktop;

/// <summary>File names that came from somebody else.</summary>
public static class FileNames
{
    private const int MaximumLength = 120;

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>A name that Windows takes, without folders and without the tricks that hide an extension.</summary>
    public static string Safe(string name, string fallback)
    {
        var letters = name.Select(letter =>
            char.IsControl(letter) || char.GetUnicodeCategory(letter) == System.Globalization.UnicodeCategory.Format ? '\0'
            : "<>:\"/\\|?*".Contains(letter, StringComparison.Ordinal) ? '-'
            : letter);
        var safe = string.Concat(letters.Where(letter => letter != '\0')).Trim().TrimEnd('.', ' ');
        if (safe.Length > MaximumLength)
        {
            var extension = Path.GetExtension(safe);
            extension = extension.Length <= 10 ? extension : "";
            safe = safe[..(MaximumLength - extension.Length)] + extension;
        }

        return safe.Length == 0 ? fallback : Reserved.Contains(safe.Split('.')[0].Trim()) ? "_" + safe : safe;
    }
}

using System.Globalization;

namespace Lintumi.Desktop.Rows;

public static class FileSize
{
    private static readonly string[] Units = ["bytes", "KB", "MB", "GB"];

    public static string Text(long bytes, CultureInfo culture)
    {
        var (size, unit) = ((double)bytes, 0);
        while (size >= 1000 && unit < Units.Length - 1)
        {
            size /= 1000;
            unit++;
        }

        return size.ToString(unit < 2 ? "0" : "0.#", culture) + " " + Units[unit];
    }
}

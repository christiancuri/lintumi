using Lintumi.Core;

namespace Lintumi.Desktop.Settings;

/// <summary>Where the main window was, kept between runs.</summary>
/// <param name="Bounds">Of the window when it is not maximized, in pixels.</param>
public sealed record WindowPlacement(ScreenRect Bounds, bool IsMaximized)
{
    /// <summary>Null on the first run, or when what is stored makes no sense.</summary>
    public static WindowPlacement? Load(SettingsFile settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.GetNumber("windowX") is { } x && settings.GetNumber("windowY") is { } y
            && settings.GetNumber("windowWidth") is > 0 and { } width && settings.GetNumber("windowHeight") is > 0 and { } height
            && Math.Abs((long)x) < 100_000 && Math.Abs((long)y) < 100_000 && width < 100_000 && height < 100_000
            ? new WindowPlacement(new ScreenRect(x, y, width, height), settings.GetFlag("windowMaximized") ?? false)
            : null;
    }

    public void Save(SettingsFile settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Set("windowX", (int)Bounds.X);
        settings.Set("windowY", (int)Bounds.Y);
        settings.Set("windowWidth", (int)Bounds.Width);
        settings.Set("windowHeight", (int)Bounds.Height);
        settings.Set("windowMaximized", IsMaximized);
    }

    /// <summary>
    /// The bounds moved, and shrunk when needed, into the screen they overlap most; in the middle of the first one when that
    /// screen is gone.
    /// </summary>
    /// <param name="areas">The screens without their taskbars, the main one first.</param>
    public static ScreenRect Fit(ScreenRect bounds, IReadOnlyList<ScreenRect> areas)
    {
        ArgumentNullException.ThrowIfNull(areas);
        if (areas.Count == 0)
        {
            return bounds;
        }

        var area = areas.MaxBy(area => Overlap(bounds, area));
        var (width, height) = (Math.Min(bounds.Width, area.Width), Math.Min(bounds.Height, area.Height));
        return Overlap(bounds, area) == 0
            ? new ScreenRect(area.X + ((area.Width - width) / 2), area.Y + ((area.Height - height) / 2), width, height)
            : new ScreenRect(
                Math.Clamp(bounds.X, area.X, area.X + area.Width - width), Math.Clamp(bounds.Y, area.Y, area.Y + area.Height - height), width, height);
    }

    private static double Overlap(ScreenRect one, ScreenRect other)
    {
        var width = Math.Min(one.X + one.Width, other.X + other.Width) - Math.Max(one.X, other.X);
        var height = Math.Min(one.Y + one.Height, other.Y + other.Height) - Math.Max(one.Y, other.Y);
        return width > 0 && height > 0 ? width * height : 0;
    }
}

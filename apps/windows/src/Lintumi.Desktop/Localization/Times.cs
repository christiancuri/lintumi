using System.Globalization;

namespace Lintumi.Desktop.Localization;

/// <summary>Dates as people say them, in the language of the app.</summary>
public sealed class Times(Strings strings, TimeProvider clock)
{
    private DateTimeFormatInfo Pattern => strings.Culture.DateTimeFormat;

    public DateTime Local(DateTimeOffset date) => TimeZoneInfo.ConvertTime(date, clock.LocalTimeZone).DateTime;

    /// <summary>Never broken between two lines.</summary>
    public string Time(DateTimeOffset date) => Write(date, "t").Replace(' ', '\u00A0');

    /// <summary>The time today, the weekday this week, else the day.</summary>
    public string Brief(DateTimeOffset date)
    {
        var now = clock.GetUtcNow();
        var (day, today) = (Local(date).Date, Local(now).Date);
        if (day == today)
        {
            return Time(date);
        }

        if (day == today.AddDays(-1))
        {
            return strings["Yesterday"];
        }

        return now - date < TimeSpan.FromDays(6) && date <= now ? Write(date, "ddd")
            : day.Year == today.Year ? Write(date, Pattern.MonthDayPattern.Replace("MMMM", "MMM", StringComparison.Ordinal))
            : Write(date, IsMonthFirst ? "MM/dd/yy" : "dd/MM/yy");
    }

    public string Day(DateTimeOffset date)
    {
        var (day, today) = (Local(date).Date, Local(clock.GetUtcNow()).Date);
        return day == today ? strings["Today"]
            : day == today.AddDays(-1) ? strings["Yesterday"]
            : Write(date, "dddd, " + Pattern.MonthDayPattern);
    }

    /// <summary>Everything, for a tooltip.</summary>
    public string Full(DateTimeOffset date) => Write(date, "g");

    public string Synced(DateTimeOffset? date) =>
        date is not { } at ? strings["Not synced yet"]
        : clock.GetUtcNow() - at < TimeSpan.FromMinutes(1) ? strings["Synced just now"]
        : strings.Format("Synced at {0}", Brief(at));

    private bool IsMonthFirst => Pattern.ShortDatePattern.StartsWith('M');

    /// <summary>ICU puts a narrow space before "PM" that few fonts have.</summary>
    private string Write(DateTimeOffset date, string format) =>
        Local(date).ToString(format, strings.Culture).Replace('\u202F', '\u00A0');
}

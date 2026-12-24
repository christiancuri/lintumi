using System.Globalization;
using Lintumi.Desktop.Localization;

namespace Lintumi.Desktop.Tests;

public sealed class TimesTests
{
    private readonly ManualTime _time = new();

    [Theory]
    [InlineData("en-US", "2026-03-18T09:05:00Z", "9:05 AM")]
    [InlineData("pt-BR", "2026-03-18T09:05:00Z", "09:05")]
    [InlineData("en-US", "2026-03-17T23:00:00Z", "Yesterday")]
    [InlineData("pt-BR", "2026-03-17T23:00:00Z", "Ontem")]
    [InlineData("en-US", "2026-03-14T10:00:00Z", "Sat")]
    [InlineData("en-US", "2026-01-05T10:00:00Z", "Jan 5")]
    [InlineData("en-US", "2025-12-31T10:00:00Z", "12/31/25")]
    [InlineData("pt-BR", "2025-12-31T10:00:00Z", "31/12/25")]
    public void Says_dates_briefly(string culture, string date, string expected) =>
        Assert.Equal(expected, Times(culture).Brief(At(date)).Replace('\u00A0', ' '));

    [Theory]
    [InlineData("en-US", "2026-03-18T01:00:00Z", "Today")]
    [InlineData("en-US", "2026-03-17T01:00:00Z", "Yesterday")]
    [InlineData("en-US", "2026-03-10T01:00:00Z", "Tuesday, March 10")]
    [InlineData("pt-BR", "2026-03-10T01:00:00Z", "terça-feira, 10 de março")]
    public void Names_days(string culture, string date, string expected) => Assert.Equal(expected, Times(culture).Day(At(date)));

    [Fact]
    public void Says_when_it_synced()
    {
        var times = Times("en-US");
        Assert.Equal("Not synced yet", times.Synced(null));
        Assert.Equal("Synced just now", times.Synced(_time.GetUtcNow().AddSeconds(-30)));
        Assert.Equal("Synced at 2:50 PM", times.Synced(_time.GetUtcNow().AddMinutes(-10)).Replace('\u00A0', ' '));
    }

    private static DateTimeOffset At(string date) => DateTimeOffset.Parse(date, CultureInfo.InvariantCulture);

    private Times Times(string culture) => new(new Strings([culture], CultureInfo.GetCultureInfo(culture)), _time);
}

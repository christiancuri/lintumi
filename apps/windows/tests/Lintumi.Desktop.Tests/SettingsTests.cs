using System.Globalization;
using Lintumi.Core;
using Lintumi.Desktop.Localization;
using Lintumi.Desktop.Settings;

namespace Lintumi.Desktop.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("lintumi-test-").FullName;

    private string File => Path.Combine(_folder, "data", "settings.json");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Starts_as_on_the_Mac()
    {
        var preferences = Load();
        Assert.True(preferences is { ShowsCodes: true, CopiesCodes: false, ClearsClipboard: true, MarksRead: true, HidesFromSharing: true });
        Assert.True(preferences is { PlaysSound: true, PopupSeconds: 10 });
        Assert.True(preferences is { NotifiesTexts: true, ShowsTextInNotifications: true, PlaysNotificationSound: true });
        Assert.Equal((PopupPosition.TopRight, AppTheme.System, AppLanguage.System), (preferences.Position, preferences.Theme, preferences.Language));
    }

    [Fact]
    public void Keeps_what_the_user_chose()
    {
        var first = Load();
        (first.CopiesCodes, first.HidesFromSharing, first.Position) = (true, false, PopupPosition.BottomRight);
        (first.Theme, first.Language, first.CustomServer) = (AppTheme.Dark, AppLanguage.Portuguese, "https://texts.example.com");
        (first.PlaysSound, first.PopupSeconds) = (false, 30);
        (first.NotifiesTexts, first.ShowsTextInNotifications, first.PlaysNotificationSound) = (false, false, false);
        var second = Load();
        Assert.True(second is { PlaysSound: false, PopupSeconds: 30 });
        Assert.True(second is { NotifiesTexts: false, ShowsTextInNotifications: false, PlaysNotificationSound: false });
        Assert.True(second is { CopiesCodes: true, HidesFromSharing: false, Position: PopupPosition.BottomRight, Theme: AppTheme.Dark });
        Assert.Equal("Ajustes", second.Strings["Settings"]);
        Assert.Equal("texts.example.com", second.Server.Host);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{\"theme\":7,\"copiesCodes\":\"yes\",\"position\":\"Middle\",\"popupSeconds\":7,\"server\":\"http://example.com\"}")]
    public void A_damaged_file_counts_as_empty(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.WriteAllText(File, content);
        var preferences = Load();
        Assert.Equal((AppTheme.System, false, PopupPosition.TopRight), (preferences.Theme, preferences.CopiesCodes, preferences.Position));
        Assert.Equal(new Uri(Preferences.DefaultServer), preferences.Server);
        Assert.Equal(10, preferences.PopupSeconds);
    }

    [Theory]
    [InlineData("https://texts.example.com", true)]
    [InlineData(" https://texts.example.com:8443 ", true)]
    [InlineData("http://localhost:3100", true)]
    [InlineData("http://127.0.0.1:3100", true)]
    [InlineData("http://texts.example.com", false)]
    [InlineData("https://name:word@texts.example.com", false)]
    [InlineData("ftp://texts.example.com", false)]
    [InlineData("texts.example.com", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Takes_only_safe_servers(string? text, bool isFine) => Assert.Equal(isFine, Preferences.ServerUrl(text) is not null);

    [Fact]
    public void The_window_comes_back_where_it_was()
    {
        var settings = new SettingsFile(File);
        Assert.Null(WindowPlacement.Load(settings));
        var placement = new WindowPlacement(new ScreenRect(-1200, 40, 1000, 700), IsMaximized: true);
        placement.Save(settings);
        Assert.Equal(placement, WindowPlacement.Load(new SettingsFile(File)));
    }

    [Fact]
    public void The_window_never_lands_off_the_screen()
    {
        ScreenRect[] screens = [new(0, 0, 1920, 1040), new(1920, 0, 1280, 720)];
        Assert.Equal(new ScreenRect(1920, 0, 1280, 720), WindowPlacement.Fit(new ScreenRect(2000, 100, 1400, 900), screens));
        Assert.Equal(new ScreenRect(320, 120, 1280, 800), WindowPlacement.Fit(new ScreenRect(-5000, 0, 1280, 800), screens));
        Assert.Equal(new ScreenRect(100, 100, 960, 600), WindowPlacement.Fit(new ScreenRect(100, 100, 960, 600), screens));
    }

    private Preferences Load() => new(new SettingsFile(File), new Strings(["en-US"], CultureInfo.GetCultureInfo("en-US")));
}

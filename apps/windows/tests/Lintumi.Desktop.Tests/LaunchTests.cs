using Lintumi.Desktop.Localization;
using Lintumi.Desktop.Settings;

namespace Lintumi.Desktop.Tests;

public sealed class LaunchTests
{
    [Fact]
    public void Reads_the_command_line()
    {
        var folder = Path.GetFullPath(Path.GetTempPath());
        var options = LaunchOptions.Parse(
            ["--demo", "--window", "codes", "--lang", "pt-BR", "--theme", "dark", "--data", folder, "--server", "http://127.0.0.1:3100"]);
        Assert.True(options is { IsDemo: true, IsBackground: false, Window: "codes", Language: AppLanguage.Portuguese, Theme: AppTheme.Dark });
        Assert.Equal((folder, 3100), (options.DataDirectory, options.Server?.Port));
        Assert.True(LaunchOptions.Parse(["--background"]).IsBackground);
        Assert.True(LaunchOptions.Parse(["----AppNotificationActivated:"]).IsBackground); // The click says what to show.
    }

    [Theory]
    [InlineData("http://example.com")]
    [InlineData("https://127.0.0.1")]
    [InlineData("http://127.0.0.1.example.com")]
    [InlineData("http://127.0.0.1@example.com")]
    [InlineData("nonsense")]
    public void The_server_can_only_be_this_PC(string server) => Assert.Null(LaunchOptions.Parse(["--server", server]).Server);

    [Fact]
    public void Ignores_what_makes_no_sense()
    {
        var options = LaunchOptions.Parse(["--data", "relative", "--theme", "pink", "--lang", "xx", "--update-feed", "https://example.com", "--server"]);
        Assert.True(options is { DataDirectory: null, Theme: null, Language: null, UpdateFeed: null, Server: null });
    }

    [Theory]
    [InlineData("photo.jpg", "photo.jpg")]
    [InlineData("../../evil.exe", "..-..-evil.exe")]
    [InlineData("a\\b:c?.txt", "a-b-c-.txt")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("name. . ", "name")]
    [InlineData("invoice\u202Efdp.exe", "invoicefdp.exe")]
    [InlineData("  ", "File")]
    public void Makes_names_that_Windows_takes(string name, string expected) => Assert.Equal(expected, FileNames.Safe(name, "File"));

    [Fact]
    public void Shortens_a_long_name_and_keeps_the_extension()
    {
        var name = FileNames.Safe(new string('a', 300) + ".jpeg", "File");
        Assert.Equal(120, name.Length);
        Assert.EndsWith(".jpeg", name, StringComparison.Ordinal);
    }

    [Fact]
    public void Draws_a_code_with_its_three_corners()
    {
        var code = QrCode.Encode("lintumi://link?v=1");
        Assert.True(code.Size >= 21 && (code.Size - 17) % 4 == 0);
        foreach (var (x, y) in new[] { (0, 0), (code.Size - 7, 0), (0, code.Size - 7) })
        {
            Assert.True(code.IsDark(x, y) && code.IsDark(x + 6, y + 6) && code.IsDark(x + 3, y + 3));
            Assert.False(code.IsDark(x + 1, y + 1));
        }
    }
}

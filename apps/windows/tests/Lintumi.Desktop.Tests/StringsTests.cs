using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Lintumi.Desktop.Localization;

namespace Lintumi.Desktop.Tests;

public sealed partial class StringsTests
{
    [Fact]
    public void Every_text_the_code_asks_for_exists()
    {
        var missing = new List<string>();
        var count = 0;
        foreach (var file in Sources())
        {
            var code = File.ReadAllText(file);
            foreach (var key in Lookups().Matches(code).SelectMany(match => Literals().Matches(match.Value)).Select(match => Regex.Unescape(match.Groups[1].Value)))
            {
                count++;
                if (!Strings.Has(key))
                {
                    missing.Add($"{Path.GetFileName(file)}: {key}");
                }
            }
        }

        Assert.Empty(missing);
        Assert.True(count > 150, $"Only {count} found: the search is broken.");
    }

    [Fact]
    public void The_texts_are_the_ones_of_the_Mac()
    {
        using var catalog = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), "../macos/Lintumi/Localizable.xcstrings")));
        var portuguese = new Strings(["pt-BR"], CultureInfo.GetCultureInfo("pt-BR"));
        var compared = 0;
        foreach (var entry in catalog.RootElement.GetProperty("strings").EnumerateObject())
        {
            var locales = entry.Value.GetProperty("localizations");
            if (!Value(locales, "en", out var english) || !Value(locales, "pt-BR", out var translated))
            {
                continue; // With a plural.
            }

            var key = Adapt(english);
            if (Strings.Has(key))
            {
                compared++;
                Assert.Equal(Adapt(translated), portuguese[key]);
            }
        }

        Assert.True(compared > 120, $"Only {compared} compared.");
    }

    [Theory]
    [InlineData("pt-BR", "Mensagens")]
    [InlineData("pt-PT", "Mensagens")]
    [InlineData("en-GB", "Messages")]
    [InlineData("ja-JP", "Messages")]
    public void Follows_Windows_until_the_user_chooses(string system, string expected)
    {
        var strings = new Strings([system], CultureInfo.GetCultureInfo(system));
        Assert.Equal(expected, strings["Messages"]);
        strings.Use(AppLanguage.Portuguese);
        Assert.Equal("Mensagens", strings["Messages"]);
        strings.Use(AppLanguage.System);
        Assert.Equal(expected, strings["Messages"]);
    }

    [Fact]
    public void Counts_people()
    {
        var strings = new Strings(["pt-BR"], CultureInfo.GetCultureInfo("pt-BR"));
        Assert.Equal("1 pessoa", strings.People(1));
        Assert.Equal("3 pessoas", strings.People(3));
    }

    private static bool Value(JsonElement locales, string language, out string value)
    {
        value = "";
        if (!locales.TryGetProperty(language, out var locale) || !locale.TryGetProperty("stringUnit", out var unit))
        {
            return false;
        }

        value = unit.GetProperty("value").GetString()!;
        return true;
    }

    /// <summary>"%1$@" is "{0}" here, and a Mac is a PC.</summary>
    private static string Adapt(string text)
    {
        var next = 0;
        return Placeholders().Replace(text, match => "{" + (match.Groups[1].Success ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) - 1 : next++) + "}")
            .Replace("Mac", "PC", StringComparison.Ordinal);
    }

    private static IEnumerable<string> Sources() => new[] { "src/Lintumi.App", "src/Lintumi.Desktop" }
        .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(Root(), folder), "*.cs", SearchOption.AllDirectories))
        .Where(file => !file.Replace('\\', '/').Contains("/obj/", StringComparison.Ordinal) && !file.EndsWith("Strings.Table.cs", StringComparison.Ordinal));

    private static string Root([CallerFilePath] string path = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "../.."));

    /// <summary>What is between the brackets of T["…"], T.Format("…" and strings["…"].</summary>
    [GeneratedRegex("""\b(?:[tT]|[sS]trings)(?:\[(?:[^\]"]|"(?:[^"\\]|\\.)*")*\]|\.Format\((?:[^,"]*"(?:[^"\\]|\\.)*"))""")]
    private static partial Regex Lookups();

    [GeneratedRegex("""(?<!== )"((?:[^"\\]|\\.)*)"(?! =>)""")]
    private static partial Regex Literals();

    [GeneratedRegex("%(?:([0-9]+)\\$)?(?:@|lld|d)")]
    private static partial Regex Placeholders();
}

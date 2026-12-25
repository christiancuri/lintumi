using System.Globalization;

namespace Lintumi.Desktop.Localization;

public enum AppLanguage
{
    System,
    English,
    Portuguese,
}

public static class Languages
{
    public static string Name(AppLanguage language) => language switch
    {
        AppLanguage.English => "en",
        AppLanguage.Portuguese => "pt-BR",
        _ => "system",
    };

    public static AppLanguage? Parse(string? name) => name switch
    {
        "en" => AppLanguage.English,
        "pt-BR" => AppLanguage.Portuguese,
        "system" => AppLanguage.System,
        _ => null,
    };
}

/// <summary>
/// The texts in the chosen language, changed without a restart. As on the Mac, the English text is the key, and the table
/// (Strings.Table.cs) has the Portuguese one.
/// </summary>
public sealed partial class Strings
{
    private readonly bool _isSystemPortuguese;
    private readonly CultureInfo _user;
    private bool _isPortuguese;

    /// <param name="systemLanguages">The languages of Windows, the preferred one first.</param>
    /// <param name="user">The region and clock of the user.</param>
    public Strings(IReadOnlyList<string> systemLanguages, CultureInfo user)
    {
        var known = systemLanguages.FirstOrDefault(name => Is(name, "pt") || Is(name, "en"));
        _isSystemPortuguese = known is not null && Is(known, "pt");
        _user = user;
        Culture = user;
        Use(AppLanguage.System);
    }

    /// <summary>Another language. What is on the screen is written again.</summary>
    public event EventHandler? Changed;

    public bool IsPortuguese => _isPortuguese;

    /// <summary>The language of the app, with the user's own clock.</summary>
    public CultureInfo Culture { get; private set; }

    public string LanguageTag => _isPortuguese ? "pt-BR" : "en-US";

    public string this[string english] =>
        !Portuguese.TryGetValue(english, out var portuguese) ? throw new KeyNotFoundException($"no such text: {english}")
        : _isPortuguese ? portuguese
        : english;

    public string Format(string english, params object[] values) => string.Format(Culture, this[english], values);

    public string People(int count) => Format(count == 1 ? "{0} person" : "{0} people", count);

    public string NewTexts(int count) => Format(count == 1 ? "{0} new text" : "{0} new texts", count);

    internal static bool Has(string english) => Portuguese.ContainsKey(english);

    internal void Use(AppLanguage language)
    {
        _isPortuguese = language == AppLanguage.System ? _isSystemPortuguese : language == AppLanguage.Portuguese;
        Culture = MakeCulture(LanguageTag, _user);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static CultureInfo MakeCulture(string tag, CultureInfo user)
    {
        var language = CultureInfo.GetCultureInfo(tag);
        if (user.TwoLetterISOLanguageName == language.TwoLetterISOLanguageName)
        {
            return user;
        }

        var culture = (CultureInfo)language.Clone();
        culture.DateTimeFormat.ShortTimePattern = user.DateTimeFormat.ShortTimePattern;
        return culture;
    }

    private static bool Is(string name, string language) =>
        name.Equals(language, StringComparison.OrdinalIgnoreCase) || name.StartsWith(language + "-", StringComparison.OrdinalIgnoreCase);
}

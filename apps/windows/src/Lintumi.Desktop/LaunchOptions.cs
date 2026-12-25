using System.Diagnostics.CodeAnalysis;
using Lintumi.Desktop.Localization;
using Lintumi.Desktop.Settings;
using Lintumi.Updates;

namespace Lintumi.Desktop;

/// <summary>
/// The command line. <c>--background</c> is how Windows starts the app at sign-in, and <c>----AppNotificationActivated:</c>
/// when a notification is clicked and it is not running. The others are for tests:
/// <code>
/// lintumi [--server http://127.0.0.1:3100] [--data C:\folder] [--update-feed http://127.0.0.1:8080]
/// lintumi --demo [--window main|code|codes|contacts|new|offline|failed|refused|link|panel]
///                [--window arrived|arrived-failed|missed]
///                [--window settings|settings-codes|settings-notifications|settings-phone|about]
///                [--popup code|copied|link|waiting] [--lang en|pt-BR] [--theme light|dark] [--hidden-from-sharing]
/// </code>
/// The demo is in debug builds only.
/// </summary>
public sealed record LaunchOptions
{
    public bool IsBackground { get; init; }

    /// <summary>Only plain http to this same PC, so that the option cannot send the account to somebody else.</summary>
    public Uri? Server { get; init; }

    public string? DataDirectory { get; init; }

    public string? UpdateFeed { get; init; }

    public bool IsDemo { get; init; }

    public string? Window { get; init; }

    public string? Popup { get; init; }

    public AppLanguage? Language { get; init; }

    public AppTheme? Theme { get; init; }

    public bool IsHiddenFromSharing { get; init; }

    [SuppressMessage("Globalization", "CA1308", Justification = "Not a comparison.")]
    public static LaunchOptions Parse(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        return new LaunchOptions
        {
            IsBackground = arguments.Contains("--background")
                || arguments.Any(argument => argument.StartsWith("----AppNotificationActivated", StringComparison.Ordinal)),
            Server = Value("--server") is { } server && Uri.TryCreate(server, UriKind.Absolute, out var url)
                && url.Scheme == Uri.UriSchemeHttp && url.IsLoopback && url.UserInfo.Length == 0 ? url : null,
            DataDirectory = Value("--data") is { } data && Path.IsPathFullyQualified(data) ? data : null,
            UpdateFeed = Updates.UpdateFeed.TryParseRehearsal(Value("--update-feed"), out var feed) ? feed : null,
            IsDemo = arguments.Contains("--demo"),
            Window = Value("--window"),
            Popup = Value("--popup"),
            Language = Languages.Parse(Value("--lang")),
            Theme = Enum.TryParse<AppTheme>(Value("--theme"), ignoreCase: true, out var theme) && Enum.IsDefined(theme) ? theme : null,
            IsHiddenFromSharing = arguments.Contains("--hidden-from-sharing"),
        };

        string? Value(string name)
        {
            for (var index = 0; index < arguments.Count - 1; index++)
            {
                if (arguments[index] == name)
                {
                    return arguments[index + 1];
                }
            }

            return null;
        }
    }
}

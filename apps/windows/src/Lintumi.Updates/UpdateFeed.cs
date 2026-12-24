using System.Diagnostics.CodeAnalysis;

namespace Lintumi.Updates;

/// <summary>Where updates come from (docs/releasing.md).</summary>
public static class UpdateFeed
{
    /// <summary>The folder on our server that holds <c>releases.win-x64.json</c> and the packages.</summary>
    public const string DefaultUrl = "https://lintumi.com/releases/windows";

    /// <summary>
    /// Reads the value of <c>--update-feed</c>, which rehearses an update from a server on this same machine. Only plain
    /// <c>http</c> to a loopback address is accepted, so the option can never point the app at somebody else's packages.
    /// </summary>
    public static bool TryParseRehearsal(string? value, [NotNullWhen(true)] out string? feedUrl)
    {
        feedUrl = Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttp
            && uri.IsLoopback
            && uri.UserInfo.Length == 0
            && uri.Query.Length == 0
            && uri.Fragment.Length == 0
            ? uri.AbsoluteUri.TrimEnd('/')
            : null;
        return feedUrl is not null;
    }
}

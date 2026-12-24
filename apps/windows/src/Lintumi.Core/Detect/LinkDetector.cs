using System.Text.RegularExpressions;

namespace Lintumi.Core;

/// <summary>
/// Finds a sign-in link. Strict on purpose, since links in texts are also how people get fooled: it must be https, look
/// like a sign-in in its own address and come with words about signing in.
/// </summary>
public static partial class LinkDetector
{
    private const string Closers = ".,;:!?')]}";

    private static readonly string[] Hints = ["login", "log-in", "signin", "sign-in", "sign_in", "magic", "auth", "entrar", "acesso"];

    public static Uri? Find(string text) =>
        Words().IsMatch(text.ToLowerInvariant()) ? Link().Matches(text).Select(match => Parse(match.Value)).FirstOrDefault(link => link is not null) : null;

    private static Uri? Parse(string text)
    {
        if (!Uri.TryCreate(text.TrimEnd(Closers.ToCharArray()), UriKind.Absolute, out var link)
            || link.Scheme != Uri.UriSchemeHttps || link.Host.Length == 0 || link.UserInfo.Length > 0)
        {
            return null;
        }

        var address = link.PathAndQuery.ToLowerInvariant();
        return Hints.Any(hint => address.Contains(hint, StringComparison.Ordinal)) ? link : null;
    }

    [GeneratedRegex(@"\b(log ?in|sign ?in|log-in|sign-in|entrar|acessar|acesse|magic link|link de acesso|iniciar sess[aã]o)\b", RegexOptions.CultureInvariant)]
    private static partial Regex Words();

    [GeneratedRegex(@"(?<![\p{L}\p{N}])https://[^\s<>""“”«»\\]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Link();
}

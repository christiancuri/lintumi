using System.Text;
using System.Text.RegularExpressions;

namespace Lintumi.Core;

/// <summary>
/// Finds a one-time code in a text. Pure: nothing leaves the PC. The same rules as the phone's <c>CodeDetector.kt</c>,
/// checked with the same cases.
/// </summary>
public static partial class CodeDetector
{
    private const int Near = 60;

    public static string? Find(string text)
    {
        var folded = Fold(text);
        var keys = Keyword().Matches(folded);
        if (keys.Count == 0)
        {
            return null;
        }

        string? best = null;
        var bestDistance = Near + 1;
        foreach (Match match in Candidate().Matches(text))
        {
            int start = match.Index, end = match.Index + match.Length;
            var group = match.Groups[1].Value;
            if (!group.Any(char.IsAsciiDigit) || !HasCleanEdges(text, start, end)
                || NotBefore().IsMatch(folded[Math.Max(0, start - 24)..start]) || NotAfter().IsMatch(folded[end..]))
            {
                continue;
            }

            var distance = keys.Min(key =>
            {
                var last = key.Index + key.Length - 1;
                return last < start ? start - last : key.Index >= end ? key.Index - end + 15 : 0;
            });
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = string.Concat(group.Where(char.IsLetterOrDigit));
            }
        }

        return best;
    }

    /// <summary><c>482 913</c> is easier to read than <c>482913</c>. Other lengths stay as they are.</summary>
    public static string Display(string code) => code.Length == 6 && code.All(char.IsAsciiDigit) ? $"{code[..3]} {code[3..]}" : code;

    /// <summary>Dates, times, amounts, links and handles have these characters glued to the number.</summary>
    private static bool HasCleanEdges(string text, int start, int end)
    {
        char before = At(text, start - 1), after = At(text, end);
        if ("$€£/\\_+@=&?*".Contains(before) || (":,.-".Contains(before) && char.IsLetterOrDigit(At(text, start - 2))))
        {
            return false;
        }

        return !"%/\\_@+=".Contains(after) && !(":,.-".Contains(after) && char.IsLetterOrDigit(At(text, end + 1)));
    }

    private static char At(string text, int index) => index >= 0 && index < text.Length ? text[index] : '\0';

    /// <summary>Lower case without accents, one unit for each unit, so that positions match the original.</summary>
    private static string Fold(string text) => string.Create(text.Length, text, (folded, source) =>
    {
        for (var index = 0; index < source.Length; index++)
        {
            var unit = source[index];
            // Half of a pair, or not a character: .NET refuses to normalize those alone.
            var isPlain = char.IsAscii(unit) || char.IsSurrogate(unit) || unit >= '\uFFFE';
            folded[index] = char.ToLowerInvariant(isPlain ? unit : unit.ToString().Normalize(NormalizationForm.FormD)[0]);
        }
    });

    [GeneratedRegex(@"\b(otp|pin|token|2fa|mfa|senha|password|passcode|codigo|code|cod|verif\w*|autentic\w*|authent\w*|confirmacao|confirmation|login|log in|sign in|one[- ]time|clave)\b", RegexOptions.CultureInvariant)]
    private static partial Regex Keyword();

    [GeneratedRegex(@"(?<![\p{L}\p{N}])(?:[A-Z]{1,3}-)?(\d{3}[ -]\d{3}|[A-Z0-9]{4,8})(?![\p{L}\p{N}])", RegexOptions.CultureInvariant)]
    private static partial Regex Candidate();

    [GeneratedRegex(@"(r\$|us\$|\$|€|£|final|ending|cartao|card|pedido|order|protocolo|protocol|conta|account|cep|cpf|cnpj|tel|telefone|phone|ligue|call|valor|cupom|coupon|promo|desconto|agencia|fatura|invoice)[\s:.#nº°*x-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex NotBefore();

    [GeneratedRegex(@"^\s*(reais|brl|usd|eur|min\b|minutos|minutes|horas|hours|dias|days|pontos|points|mb|gb|km|%|h\b)", RegexOptions.CultureInvariant)]
    private static partial Regex NotAfter();
}

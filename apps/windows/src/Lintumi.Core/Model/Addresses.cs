using System.Globalization;
using System.Text;

namespace Lintumi.Core;

/// <summary>Phone numbers, short codes and senders with a name.</summary>
public static class Addresses
{
    /// <summary>As on the phone: a sender with letters cannot get an answer.</summary>
    public static bool CanReply(string address) => !HasLetter(address) && address.EnumerateRunes().Any(Rune.IsNumber);

    /// <summary>Long enough to be somebody's phone.</summary>
    public static bool IsPhone(string address) => CanReply(address) && Digits(address).Length >= 7;

    public static bool IsShortCode(string address) => CanReply(address) && Digits(address).Length < 7;

    /// <summary>Spaces out the numbers of Brazil and North America. Others stay as they are.</summary>
    public static string Format(string address)
    {
        var number = Digits(address);
        if (!address.StartsWith('+') || number.Length != address.Length - 1)
        {
            return address;
        }

        if (number.StartsWith("55", StringComparison.Ordinal) && number.Length is 12 or 13)
        {
            return $"+55 {number[2..4]} {number[4..^4]}-{number[^4..]}";
        }

        return number.StartsWith('1') && number.Length == 11 ? $"+1 {number[1..4]} {number[4..7]}-{number[7..]}" : address;
    }

    /// <summary>Two letters of a name, or null when there is none.</summary>
    public static string? Initials(string name)
    {
        var words = name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(word => Letters(word).FirstOrDefault()).OfType<string>().ToList();
        return words.Count switch
        {
            0 => null,
            1 => string.Concat(Letters(name).Take(2)).ToUpperInvariant(),
            _ => (words[0] + words[^1]).ToUpperInvariant(),
        };
    }

    internal static string Digits(string address) => string.Concat(address.Where(char.IsAsciiDigit));

    internal static bool HasLetter(string text) => text.EnumerateRunes().Any(Rune.IsLetter);

    /// <summary>Whether what was typed may be this known address: <c>5550-0118</c> and <c>+55 11 5550-0118</c>.</summary>
    internal static bool MayBeSame(string typed, string known)
    {
        if (string.Equals(typed, known, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string a = Digits(typed), b = Digits(known);
        if (!IsPhone(typed) || !IsPhone(known))
        {
            return CanReply(typed) && CanReply(known) && a == b;
        }

        if (typed.StartsWith('+') && known.StartsWith('+'))
        {
            return a == b;
        }

        var local = a.TrimStart('0');
        return local.Length >= 8 && b.EndsWith(local, StringComparison.Ordinal);
    }

    /// <summary>Whole letters, with their accents.</summary>
    private static IEnumerable<string> Letters(string text)
    {
        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            var element = elements.GetTextElement();
            if (Rune.DecodeFromUtf16(element, out var first, out _) == System.Buffers.OperationStatus.Done && Rune.IsLetter(first))
            {
                yield return element;
            }
        }
    }
}

using System.Buffers;

namespace Lintumi.Core;

/// <summary>Base64url without padding, as every binary value of the contract.</summary>
public static class Base64Url
{
    private static readonly SearchValues<char> Alphabet =
        SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_");

    public static string Encode(ReadOnlySpan<byte> data) => System.Buffers.Text.Base64Url.EncodeToString(data);

    public static byte[] Decode(string text)
    {
        // The decoder of .NET also takes padding and white space.
        if (text.AsSpan().ContainsAnyExcept(Alphabet))
        {
            throw new CryptoException(CryptoError.Malformed);
        }

        try
        {
            return System.Buffers.Text.Base64Url.DecodeFromChars(text);
        }
        catch (FormatException)
        {
            throw new CryptoException(CryptoError.Malformed);
        }
    }
}

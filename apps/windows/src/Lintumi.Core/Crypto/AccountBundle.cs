using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Lintumi.Core;

/// <summary>The account's secrets. Made by the phone, known to linked devices only.</summary>
public sealed record AccountBundle
{
    public required int V { get; init; }

    public required int Epoch { get; init; }

    /// <summary>The key of every epoch, so old records stay readable.</summary>
    public required IReadOnlyDictionary<string, string> Keys { get; init; }

    /// <summary>Never rotates: record ids stay stable.</summary>
    public required string ConvKey { get; init; }

    internal static AccountBundle Parse(ReadOnlySpan<byte> json)
    {
        AccountBundle bundle;
        try
        {
            bundle = CoreJson.Decode<AccountBundle>(json);
        }
        catch (JsonException)
        {
            throw new CryptoException(CryptoError.Malformed);
        }

        var isGood = bundle.V == 1 && bundle.Keys.ContainsKey(bundle.Epoch.ToString(CultureInfo.InvariantCulture))
            && IsKey(bundle.ConvKey) && bundle.Keys.Values.All(IsKey);
        return isGood ? bundle : throw new CryptoException(CryptoError.Malformed);
    }

    /// <summary>
    /// A rotation is wrapped without a shared secret, so anyone could make one. Only a device of the account knows the
    /// old keys: a bundle without them is a forgery, by the server for example.
    /// </summary>
    public bool Continues(AccountBundle old) =>
        Epoch > old.Epoch && ConvKey == old.ConvKey && old.Keys.All(pair => Keys.TryGetValue(pair.Key, out var key) && key == pair.Value);

    public bool Equals(AccountBundle? other) =>
        other is not null && V == other.V && Epoch == other.Epoch && ConvKey == other.ConvKey && Keys.Count == other.Keys.Count
        && Keys.All(pair => other.Keys.TryGetValue(pair.Key, out var key) && key == pair.Value);

    public override int GetHashCode() => HashCode.Combine(V, Epoch, ConvKey, Keys.Count);

    /// <summary>Nothing secret, in case it ends in a log.</summary>
    public override string ToString() => $"AccountBundle(epoch {Epoch})";

    private static bool IsKey(string? text) => text is not null && Base64Url.Decode(text).Length == 32;
}

/// <summary>The derived AES keys of a bundle, ready to seal and open. Safe to use from any thread.</summary>
public sealed partial class KeyRing
{
    private readonly Dictionary<int, byte[]> _keys = [];

    public KeyRing(AccountBundle bundle)
    {
        Bundle = bundle;
        foreach (var (name, value) in bundle.Keys)
        {
            var epoch = ParseEpoch(name) ?? throw new CryptoException(CryptoError.Malformed);
            _keys[epoch] = Hkdf(Base64Url.Decode(value), new byte[32], "lintumi/v1/enc");
        }
    }

    public AccountBundle Bundle { get; }

    internal static byte[] Hkdf(byte[] ikm, byte[] salt, string info) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 32, salt, Encoding.UTF8.GetBytes(info));

    /// <summary>A positive number, written in the only way it can be.</summary>
    internal static int? ParseEpoch(string text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var epoch) && epoch > 0 && text[0] != '0' ? epoch : null;

    private byte[] Key(int epoch) => _keys.TryGetValue(epoch, out var key) ? key : throw new CryptoException(CryptoError.MissingEpoch, epoch);
}

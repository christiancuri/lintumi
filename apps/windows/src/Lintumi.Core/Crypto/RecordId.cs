using System.Security.Cryptography;
using System.Text;

namespace Lintumi.Core;

/// <summary>Ids the phone makes. The PC needs them only to check that it agrees with the contract.</summary>
public static class RecordId
{
    public static string Make(string convKey, string text) =>
        Base64Url.Encode(HMACSHA256.HashData(Base64Url.Decode(convKey), Encoding.UTF8.GetBytes(text)).AsSpan(0, 16));

    /// <summary>Sorted by UTF-8 bytes. An ordinal comparison of strings goes by UTF-16 units, which is not the same.</summary>
    public static string ConversationText(IEnumerable<string> addresses) =>
        "conv|" + string.Join(',', addresses.Order(Comparer<string>.Create(CompareUtf8)));

    public static string MessageText(string installId, string provider, string rowId) => $"msg|{installId}|{provider}|{rowId}";

    public static string ContactText(string address) => "contact|" + address;

    public static string SimText(string installId, string subscriptionId) => $"sim|{installId}|{subscriptionId}";

    private static int CompareUtf8(string a, string b) => Encoding.UTF8.GetBytes(a).AsSpan().SequenceCompareTo(Encoding.UTF8.GetBytes(b));
}

/// <summary>What the QR code says.</summary>
public sealed record PairingLink(string PairingId, string PublicKey, byte[] Secret)
{
    public string Text => $"lintumi://link?id={PairingId}&k={PublicKey}&s={Base64Url.Encode(Secret)}";

    /// <summary>Without the secret, in case it ends in a log.</summary>
    public override string ToString() => $"PairingLink({PairingId})";
}

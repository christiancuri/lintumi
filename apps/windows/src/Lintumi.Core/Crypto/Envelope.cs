using System.Security.Cryptography;
using System.Text;

namespace Lintumi.Core;

/// <summary>What a ciphertext is, bound to it so the server cannot move it around.</summary>
public sealed record EnvelopeKind
{
    private EnvelopeKind(string text) => Text = text;

    public static EnvelopeKind Message { get; } = new("message");

    public static EnvelopeKind Contact { get; } = new("contact");

    public static EnvelopeKind Sim { get; } = new("sim");

    public static EnvelopeKind Attachment { get; } = new("attachment");

    internal string Text { get; }

    public static EnvelopeKind Command(CommandType type, long expiresAt) => new(FormattableString.Invariant($"command:{Wire<CommandType>.Name(type)}:{expiresAt}"));

    internal string Aad(string id) => $"lintumi/v1|{Text}|{id}";
}

public sealed partial class KeyRing
{
    public string Seal(ReadOnlySpan<byte> plaintext, EnvelopeKind kind, string id) => Seal(plaintext, kind, id, Gcm.NewNonce());

    /// <summary><paramref name="nonce"/> is for the test vectors only: it must never repeat under one key.</summary>
    internal string Seal(ReadOnlySpan<byte> plaintext, EnvelopeKind kind, string id, byte[] nonce)
    {
        var body = Gcm.Seal(Key(Bundle.Epoch), nonce, plaintext, kind.Aad(id));
        return FormattableString.Invariant($"v1.{Bundle.Epoch}.{Base64Url.Encode(nonce)}.{Base64Url.Encode(body)}");
    }

    public byte[] Open(string envelope, EnvelopeKind kind, string id)
    {
        var parts = envelope.Split('.');
        if (parts.Length != 4 || parts[0] != "v1" || ParseEpoch(parts[1]) is not { } epoch)
        {
            throw new CryptoException(CryptoError.Malformed);
        }

        return Gcm.Open(Key(epoch), Base64Url.Decode(parts[2]), Base64Url.Decode(parts[3]), kind.Aad(id));
    }

    /// <summary>An attachment is raw bytes: <c>nonce || ciphertext || tag</c>.</summary>
    public byte[] SealAttachment(ReadOnlySpan<byte> plaintext, string id) => SealAttachment(plaintext, id, Gcm.NewNonce());

    internal byte[] SealAttachment(ReadOnlySpan<byte> plaintext, string id, byte[] nonce) =>
        [.. nonce, .. Gcm.Seal(Key(Bundle.Epoch), nonce, plaintext, EnvelopeKind.Attachment.Aad(id))];

    public byte[] OpenAttachment(ReadOnlySpan<byte> body, string id, int epoch)
    {
        if (body.Length < Gcm.NonceSize + Gcm.TagSize)
        {
            throw new CryptoException(CryptoError.Malformed);
        }

        return Gcm.Open(Key(epoch), body[..Gcm.NonceSize], body[Gcm.NonceSize..], EnvelopeKind.Attachment.Aad(id));
    }
}

/// <summary>AES-256-GCM. The tag follows the ciphertext.</summary>
internal static class Gcm
{
    public const int NonceSize = 12;
    public const int TagSize = 16;

    public static byte[] NewNonce() => RandomNumberGenerator.GetBytes(NonceSize);

    public static byte[] Seal(byte[] key, byte[] nonce, ReadOnlySpan<byte> plaintext, string aad)
    {
        var body = new byte[plaintext.Length + TagSize];
        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plaintext, body.AsSpan(0, plaintext.Length), body.AsSpan(plaintext.Length), Encoding.UTF8.GetBytes(aad));
        return body;
    }

    public static byte[] Open(byte[] key, ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> body, string aad)
    {
        if (nonce.Length != NonceSize || body.Length < TagSize)
        {
            throw new CryptoException(CryptoError.Malformed);
        }

        var plaintext = new byte[body.Length - TagSize];
        using var aes = new AesGcm(key, TagSize);
        try
        {
            aes.Decrypt(nonce, body[..^TagSize], body[^TagSize..], plaintext, Encoding.UTF8.GetBytes(aad));
        }
        catch (CryptographicException)
        {
            throw new CryptoException(CryptoError.CannotOpen);
        }

        return plaintext;
    }
}

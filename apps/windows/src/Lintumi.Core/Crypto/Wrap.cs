using System.Security.Cryptography;

namespace Lintumi.Core;

/// <summary>The account bundle, sealed by the phone for one device.</summary>
/// <param name="PublicKey">The phone's one-time public key.</param>
public sealed record WrappedBundle(string PublicKey, string Wrapped);

/// <summary>What ties a wrap to its purpose.</summary>
public sealed class WrapContext
{
    private WrapContext(byte[] secret, string info) => (Secret, Info) = (secret, info);

    /// <summary>The QR code's secret, or empty for a rotation.</summary>
    internal byte[] Secret { get; }

    internal string Info { get; }

    public static WrapContext Pair(string id, byte[] secret) => new(secret, "lintumi/v1/pair|" + id);

    public static WrapContext Rotate(string deviceId, int epoch) => new([], FormattableString.Invariant($"lintumi/v1/rotate|{deviceId}|{epoch}"));
}

internal static class Wrap
{
    /// <summary>The phone's side. The PC never wraps: this is here for the vectors and the tests.</summary>
    internal static WrappedBundle Seal(byte[] json, string devicePublicKey, WrapContext context, AgreementKey? ephemeral = null, byte[]? nonce = null)
    {
        var device = Base64Url.Decode(devicePublicKey);
        using var made = ephemeral is null ? AgreementKey.Create() : null;
        var phone = ephemeral ?? made!;
        nonce ??= Gcm.NewNonce();
        var body = Gcm.Seal(WrapKey(phone, device, [.. device, .. phone.PublicKey], context), nonce, json, context.Info);
        return new(Base64Url.Encode(phone.PublicKey), Base64Url.Encode(nonce) + "." + Base64Url.Encode(body));
    }

    public static AccountBundle Open(WrappedBundle value, AgreementKey device, WrapContext context)
    {
        var parts = value.Wrapped.Split('.');
        if (parts.Length != 2)
        {
            throw new CryptoException(CryptoError.Malformed);
        }

        var phone = Base64Url.Decode(value.PublicKey);
        var key = WrapKey(device, phone, [.. device.PublicKey, .. phone], context);
        var json = Gcm.Open(key, Base64Url.Decode(parts[0]), Base64Url.Decode(parts[1]), context.Info);
        try
        {
            return AccountBundle.Parse(json);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(json);
            CryptographicOperations.ZeroMemory(key);
        }
    }

    /// <summary>The salt is over the new device's key first, then the phone's: the same on both sides.</summary>
    private static byte[] WrapKey(AgreementKey own, byte[] other, byte[] salt, WrapContext context)
    {
        var shared = own.SharedSecret(other);
        byte[] ikm = [.. shared, .. context.Secret];
        try
        {
            return KeyRing.Hkdf(ikm, SHA256.HashData(salt), context.Info);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(shared);
            CryptographicOperations.ZeroMemory(ikm);
        }
    }
}

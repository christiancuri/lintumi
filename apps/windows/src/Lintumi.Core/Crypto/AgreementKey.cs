using System.Security.Cryptography;

namespace Lintumi.Core;

/// <summary>A P-256 key pair for ECDH: this device's, or in tests the phone's one-time key.</summary>
internal sealed class AgreementKey : IDisposable
{
    private readonly ECDiffieHellman _key;

    private AgreementKey(ECDiffieHellman key)
    {
        _key = key;
        var point = key.ExportParameters(includePrivateParameters: false).Q;
        PublicKey = [4, .. point.X!, .. point.Y!];
    }

    /// <summary>65 bytes, uncompressed.</summary>
    public byte[] PublicKey { get; }

    public static AgreementKey Create() => new(ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256));

    /// <summary>PKCS #8 has the public half too: not every Windows can work it out from the private one.</summary>
    public static AgreementKey FromPkcs8(byte[] data)
    {
        var key = ECDiffieHellman.Create();
        try
        {
            key.ImportPkcs8PrivateKey(data, out _);
            return new(key);
        }
        catch (Exception error) when (IsBadKey(error))
        {
            key.Dispose();
            throw new CryptoException(CryptoError.Malformed);
        }
    }

    internal static AgreementKey FromParts(byte[] privateKey, byte[] publicKey) =>
        new(ECDiffieHellman.Create(Parameters(publicKey) with { D = privateKey }));

    public byte[] ExportPkcs8() => _key.ExportPkcs8PrivateKey();

    /// <summary>The X coordinate of the shared point, 32 bytes. Throws for a key that is not a point of the curve.</summary>
    public byte[] SharedSecret(byte[] otherPublicKey)
    {
        if (otherPublicKey.Length != 65 || otherPublicKey[0] != 4)
        {
            throw new CryptoException(CryptoError.CannotOpen);
        }

        try
        {
            using var other = ECDiffieHellman.Create(Parameters(otherPublicKey));
            using var publicKey = other.PublicKey;
            return _key.DeriveRawSecretAgreement(publicKey);
        }
        catch (Exception error) when (IsBadKey(error))
        {
            throw new CryptoException(CryptoError.CannotOpen);
        }
    }

    public void Dispose() => _key.Dispose();

    /// <summary>Windows says that a point outside the curve is a curve it does not support.</summary>
    private static bool IsBadKey(Exception error) => error is CryptographicException or PlatformNotSupportedException;

    private static ECParameters Parameters(byte[] publicKey) => new()
    {
        Curve = ECCurve.NamedCurves.nistP256,
        Q = new ECPoint { X = publicKey[1..33], Y = publicKey[33..65] },
    };
}

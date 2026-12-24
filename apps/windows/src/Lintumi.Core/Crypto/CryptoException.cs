namespace Lintumi.Core;

public enum CryptoError
{
    Malformed,

    /// <summary>Wrong key, wrong context or changed data.</summary>
    CannotOpen,

    /// <summary>The bundle has no key for this epoch: ask <c>GET /keys/me</c>.</summary>
    MissingEpoch,

    /// <summary>A rotated bundle that does not continue the one this PC has.</summary>
    UntrustedBundle,
}

public sealed class CryptoException(CryptoError error, int? epoch = null) : Exception("crypto: " + error)
{
    public CryptoError Error { get; } = error;

    /// <summary>For <see cref="CryptoError.MissingEpoch"/>.</summary>
    public int? Epoch { get; } = epoch;
}

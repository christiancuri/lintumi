namespace Lintumi.Core.Tests;

/// <summary>The file every client must pass, linked from the repository on purpose.</summary>
internal sealed record Vectors(
    AccountBundle Bundle,
    IReadOnlyList<Vectors.HkdfCase> Hkdf,
    IReadOnlyList<Vectors.EnvelopeCase> Envelopes,
    IReadOnlyList<Vectors.AttachmentCase> Attachments,
    Vectors.IdCases Ids,
    Vectors.WrapCase Pairing,
    Vectors.WrapCase Rotation)
{
    public static Vectors Load() =>
        CoreJson.Decode<Vectors>(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "vectors", "crypto.json")));

    internal sealed record HkdfCase(string Name, string Ikm, string Salt, string Info, string Okm);

    internal sealed record EnvelopeCase(string Name, int Epoch, string Kind, string Id, string Aad, string Nonce, string Plaintext, string Envelope);

    internal sealed record AttachmentCase(int Epoch, string Id, string Aad, string Nonce, string Plaintext, string Body);

    internal sealed record IdCases(string ConvKey, IReadOnlyList<IdCase> Cases);

    internal sealed record IdCase(
        string Kind, string Text, string Id, IReadOnlyList<string>? Addresses = null, string? InstallId = null, string? Provider = null,
        string? RowId = null, string? Address = null, string? SubscriptionId = null);

    /// <summary>A pairing, or a rotation when it has a <paramref name="DeviceId"/>.</summary>
    internal sealed record WrapCase(
        string DevicePrivateKey, string DevicePublicKey, string PhonePrivateKey, string PhonePublicKey, string Info, string Nonce,
        string BundleJson, string Wrapped, string? PairingId = null, string? Link = null, string? Secret = null, string? DeviceId = null,
        int Epoch = 0)
    {
        public AgreementKey Device() => AgreementKey.FromParts(Base64Url.Decode(DevicePrivateKey), Base64Url.Decode(DevicePublicKey));

        public AgreementKey Phone() => AgreementKey.FromParts(Base64Url.Decode(PhonePrivateKey), Base64Url.Decode(PhonePublicKey));
    }
}

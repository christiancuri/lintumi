using System.Security.Cryptography;

namespace Lintumi.Core;

/// <summary>A QR code to show, and what is needed to claim it.</summary>
public sealed class LinkOffer
{
    internal LinkOffer(PairingLink link, DateTimeOffset expiresAt, string pollToken, string deviceKey)
    {
        Link = link;
        ExpiresAt = expiresAt;
        PollToken = pollToken;
        DeviceKey = deviceKey;
    }

    /// <summary>Its <see cref="PairingLink.Text"/> goes in the QR code, and nowhere else.</summary>
    public PairingLink Link { get; }

    public DateTimeOffset ExpiresAt { get; }

    internal string PollToken { get; }

    internal string DeviceKey { get; }
}

/// <summary>
/// The code was used or expired. After a lost answer to a claim, too: the server gives the session only once.
/// </summary>
public sealed class CodeSpentException : Exception;

/// <summary>Links this PC to a phone: makes the QR code, then waits for the phone to scan it.</summary>
public sealed class Linker(Uri server, ITransport transport, IAccountStore store)
{
    private const int NameLength = 80;

    private readonly ApiClient _api = new(server, transport, store, account: null);

    public async Task<LinkOffer> OfferAsync(string deviceName, CancellationToken cancellation = default)
    {
        using var key = AgreementKey.Create();
        var publicKey = Base64Url.Encode(key.PublicKey);
        var pairing = await _api.CallAsync<CreatedPairing>(
            "POST", "pairings", new { publicKey, kind = "windows", name = Shorten(deviceName) }, auth: false, cancellation);
        return new(
            new PairingLink(pairing.Id, publicKey, RandomNumberGenerator.GetBytes(32)),
            UnixTime.FromMilliseconds(pairing.ExpiresAt),
            pairing.PollToken,
            Base64Url.Encode(key.ExportPkcs8()));
    }

    /// <summary>Asks once; the server allows one every 2 seconds. Null while the phone has not approved it.</summary>
    public async Task<Account?> ClaimAsync(LinkOffer offer, CancellationToken cancellation = default)
    {
        ApiResponse response;
        try
        {
            response = await _api.SendAsync(
                "POST", $"pairings/{Uri.EscapeDataString(offer.Link.PairingId)}/claim", new { offer.PollToken }, auth: false, cancellation);
        }
        catch (ApiException error) when (error.Status is 404 or 409 or 410)
        {
            throw new CodeSpentException();
        }

        if (response.Status != 200)
        {
            return null;
        }

        var claimed = CoreJson.Decode<ClaimedPairing>(response.Body);
        using var key = AgreementKey.FromPkcs8(Base64Url.Decode(offer.DeviceKey));
        var bundle = Wrap.Open(
            new WrappedBundle(claimed.PublicKey, claimed.Wrapped), key, WrapContext.Pair(offer.Link.PairingId, offer.Link.Secret));
        var account = new Account
        {
            UserId = claimed.Session.User.Id,
            Email = claimed.Session.User.Email,
            DeviceId = claimed.Session.Device.Id,
            AccessToken = claimed.Session.AccessToken,
            RefreshToken = claimed.Session.RefreshToken,
            Bundle = bundle,
            DeviceKey = offer.DeviceKey,
        };
        store.Save(account);
        return account;
    }

    /// <summary>1 to 80 characters, without cutting one in half.</summary>
    private static string Shorten(string name)
    {
        name = name.Trim();
        if (name.Length > NameLength)
        {
            name = name[..(char.IsHighSurrogate(name[NameLength - 1]) ? NameLength - 1 : NameLength)].TrimEnd();
        }

        return name.Length == 0 ? "PC" : name;
    }
}

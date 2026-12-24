using System.Text.Json.Serialization;

namespace Lintumi.Core;

/// <summary>Everything secret this PC keeps about the account. It lives in the secret store, as one item.</summary>
public sealed record Account
{
    [JsonInclude, JsonRequired]
    public string UserId { get; internal init; } = "";

    [JsonInclude, JsonRequired]
    public string Email { get; internal init; } = "";

    [JsonInclude, JsonRequired]
    public string DeviceId { get; internal init; } = "";

    [JsonInclude, JsonRequired]
    internal string AccessToken { get; init; } = "";

    [JsonInclude, JsonRequired]
    internal string RefreshToken { get; init; } = "";

    [JsonInclude, JsonRequired]
    internal AccountBundle Bundle { get; init; } = null!;

    /// <summary>The device key, PKCS #8 in base64url: rotated bundles are wrapped for it.</summary>
    [JsonInclude, JsonRequired]
    internal string DeviceKey { get; init; } = "";

    /// <summary>Nothing secret, in case it ends in a log.</summary>
    public override string ToString() => $"Account({DeviceId})";

    internal AgreementKey OpenDeviceKey() => AgreementKey.FromPkcs8(Base64Url.Decode(DeviceKey));
}

/// <summary>Where the account is kept. Calls never overlap for one link.</summary>
public interface IAccountStore
{
    /// <summary>Null when this PC is not linked.</summary>
    Account? Load();

    void Save(Account account);

    void Delete();
}

/// <summary>Keeps the account in a secret store.</summary>
public sealed class AccountStore(ISecretStore secrets) : IAccountStore
{
    public Account? Load() => secrets.Load() is { } data ? CoreJson.Decode<Account>(data) : null;

    public void Save(Account account) => secrets.Save(CoreJson.Encode(account));

    public void Delete() => secrets.Delete();
}

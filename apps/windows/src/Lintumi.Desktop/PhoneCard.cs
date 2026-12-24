namespace Lintumi.Desktop;

// Whether texts can go out now.
public sealed partial class AppModel
{
    public bool IsPhoneUp => IsConnected && Phone?.Online == true;

    public string PhoneTitle => T[!IsConnected ? "No connection" : Phone?.Online == true ? "Phone connected" : "Phone offline"];

    public string PhoneDetail =>
        !IsConnected ? T["Trying again"]
        : Phone?.Online == true ? Times.Synced(SyncedAt)
        : Phone?.LastSeenAt is { } seen ? T.Format("Last seen {0}", Times.Brief(DateTimeOffset.FromUnixTimeMilliseconds(seen)))
        : T["Open lintumi on it"];
}

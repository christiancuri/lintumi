using System.Security.Cryptography;
using System.Threading.Channels;
using Lintumi.Core;

namespace Lintumi.TestServer;

/// <summary>An answer with a code of the contract.</summary>
internal sealed class Refusal(int status, string code) : Exception(code)
{
    public int Status { get; } = status;

    public string Code { get; } = code;
}

/// <summary>A record and its last change. No value: it was deleted.</summary>
internal sealed record Synced<T>(long Seq, T? Value)
    where T : class;

internal sealed class DeviceState
{
    public string Id { get; } = Guid.NewGuid().ToString();

    public required string Kind { get; init; }

    public required string Name { get; init; }

    public string? PublicKey { get; init; }

    public long CreatedAt { get; } = Clock.Now();

    public long LastSeenAt { get; set; } = Clock.Now();

    /// <summary>It was approved, but did not pick up its session yet.</summary>
    public long? UnclaimedUntil { get; set; }

    public DeviceKey? Key { get; set; }

    /// <summary>The refresh token of a session that made no request yet.</summary>
    public string? UnusedSession { get; set; }

    public List<EventStream> Streams { get; } = [];

    public bool IsPhone => Kind == "android";
}

internal sealed class AccountState
{
    public string Id { get; } = Guid.NewGuid().ToString();

    public required string Email { get; init; }

    public required string Password { get; init; }

    public long Seq { get; set; }

    public int Epoch { get; set; } = 1;

    public List<DeviceState> Devices { get; } = [];

    public Dictionary<string, Synced<Message>> Messages { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, Synced<Contact>> Contacts { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, Synced<SimRecord>> Sims { get; } = new(StringComparer.Ordinal);

    /// <summary>Oldest first.</summary>
    public List<Command> Commands { get; } = [];

    public Dictionary<string, (string Epoch, byte[] Body)> Attachments { get; } = new(StringComparer.Ordinal);

    public DeviceState? Phone => Devices.Find(device => device.IsPhone);

    public IEnumerable<DeviceState> Linked =>
        Devices.Where(device => !device.IsPhone && (device.UnclaimedUntil is not { } until || until > Clock.Now()));
}

internal sealed class PairingState
{
    public string Id { get; } = Base64Url.Encode(RandomNumberGenerator.GetBytes(16));

    public string PollToken { get; } = Tokens.Create();

    public required string PublicKey { get; init; }

    public required string Kind { get; init; }

    public required string Name { get; init; }

    public long ExpiresAt { get; } = Clock.Now() + (5 * 60 * 1000);

    public AccountState? Account { get; set; }

    public DeviceState? Device { get; set; }

    public WrappedBundle? Answer { get; set; }

    public bool IsClaimed { get; set; }
}

/// <summary>An access token.</summary>
internal sealed record AccessState(AccountState Account, DeviceState Device, string SessionId)
{
    public bool IsExpired { get; set; }
}

internal sealed record RefreshState(AccountState Account, DeviceState Device)
{
    public long? RotatedAt { get; set; }

    public string? Successor { get; set; }

    public bool IsReplaced { get; set; }
}

/// <summary>An open <c>GET /events</c>.</summary>
internal sealed class EventStream
{
    private readonly Channel<string> _lines = Channel.CreateUnbounded<string>();

    public ChannelReader<string> Lines => _lines.Reader;

    public void Send(string name, object data) =>
        _lines.Writer.TryWrite($"event: {name}\ndata: {System.Text.Encoding.UTF8.GetString(CoreJson.Encode(data))}\n\n");

    public void Ping() => _lines.Writer.TryWrite(": ping\n\n");

    public void End() => _lines.Writer.TryComplete();
}

internal static class Clock
{
    public static long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
}

internal static class Tokens
{
    public static string Create() => Base64Url.Encode(RandomNumberGenerator.GetBytes(32));
}

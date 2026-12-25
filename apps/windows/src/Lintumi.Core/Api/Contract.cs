using System.Text.Json;
using System.Text.Json.Serialization;

namespace Lintumi.Core;

// The wire types of docs/api.md. Times are milliseconds since the epoch.

[JsonConverter(typeof(WireConverter<CommandType>))]
public enum CommandType
{
    [JsonStringEnumMemberName("send")] Send,
    [JsonStringEnumMemberName("mark_read")] MarkRead,
    [JsonStringEnumMemberName("delete")] Delete,
}

[JsonConverter(typeof(WireConverter<CommandState>))]
public enum CommandState
{
    [JsonStringEnumMemberName("queued")] Queued,
    [JsonStringEnumMemberName("accepted")] Accepted,
    [JsonStringEnumMemberName("sent")] Sent,
    [JsonStringEnumMemberName("delivered")] Delivered,
    [JsonStringEnumMemberName("failed")] Failed,
    [JsonStringEnumMemberName("expired")] Expired,
    [JsonStringEnumMemberName("uncertain")] Uncertain,
}

[JsonConverter(typeof(WireConverter<Direction>))]
public enum Direction
{
    [JsonStringEnumMemberName("in")] Incoming,
    [JsonStringEnumMemberName("out")] Outgoing,
}

[JsonConverter(typeof(WireConverter<MessageStatus>))]
public enum MessageStatus
{
    [JsonStringEnumMemberName("received")] Received,
    [JsonStringEnumMemberName("pending")] Pending,
    [JsonStringEnumMemberName("sent")] Sent,
    [JsonStringEnumMemberName("delivered")] Delivered,
    [JsonStringEnumMemberName("failed")] Failed,
}

public static class CommandStates
{
    /// <summary>The phone has not finished with it yet.</summary>
    public static bool IsActive(this CommandState state) => state is CommandState.Queued or CommandState.Accepted;
}

public sealed record Message
{
    public required string Id { get; init; }

    public required string ConversationId { get; init; }

    public required Direction Direction { get; init; }

    public required long At { get; init; }

    public required bool Read { get; init; }

    public required MessageStatus Status { get; init; }

    public required string Payload { get; init; }

    public required long Seq { get; init; }
}

public sealed record Contact
{
    public required string Id { get; init; }

    public required string Payload { get; init; }

    public required long Seq { get; init; }
}

public sealed record SimRecord
{
    public required string Id { get; init; }

    public required string Payload { get; init; }

    public required long Seq { get; init; }
}

public sealed record Command
{
    public required string Id { get; init; }

    public required CommandType Type { get; init; }

    public required string Payload { get; init; }

    public required CommandState State { get; init; }

    public string? ErrorCode { get; init; }

    public string? MessageId { get; init; }

    public required long CreatedAt { get; init; }

    public required long ExpiresAt { get; init; }

    public required string DeviceId { get; init; }

    public required long Seq { get; init; }
}

/// <summary>A changed record, or the trace of a deleted one, which has no <paramref name="Record"/>.</summary>
internal sealed record Change<T>(string Id, T? Record)
    where T : class;

internal sealed record Changes
{
    [JsonConverter(typeof(ChangesConverter<Message>))]
    public required IReadOnlyList<Change<Message>> Messages { get; init; }

    [JsonConverter(typeof(ChangesConverter<Contact>))]
    public required IReadOnlyList<Change<Contact>> Contacts { get; init; }

    /// <summary>Servers up to 0.3.0 leave it out.</summary>
    [JsonConverter(typeof(ChangesConverter<SimRecord>))]
    public IReadOnlyList<Change<SimRecord>> Sims { get; init; } = [];

    [JsonConverter(typeof(LossyConverter<Command>))]
    public required IReadOnlyList<Command> Commands { get; init; }

    public required long Seq { get; init; }

    public required bool HasMore { get; init; }
}

/// <summary>Skips what it cannot read: one odd record must not stop the sync.</summary>
internal class LossyConverter<T> : JsonConverter<IReadOnlyList<T>>
{
    public override IReadOnlyList<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException();
        }

        var items = new List<T>();
        foreach (var element in document.RootElement.EnumerateArray())
        {
            try
            {
                items.Add(ReadItem(element, options));
            }
            catch (JsonException)
            {
                // Skipped.
            }
        }

        return items;
    }

    public override void Write(Utf8JsonWriter writer, IReadOnlyList<T> value, JsonSerializerOptions options) => throw new NotSupportedException();

    protected virtual T ReadItem(JsonElement element, JsonSerializerOptions options) => element.Deserialize<T>(options) ?? throw new JsonException();
}

internal sealed class ChangesConverter<T> : LossyConverter<Change<T>>
    where T : class
{
    private sealed record Head(string Id, bool? Deleted = null);

    protected override Change<T> ReadItem(JsonElement element, JsonSerializerOptions options)
    {
        var head = element.Deserialize<Head>(options) ?? throw new JsonException();
        return new(head.Id, head.Deleted == true ? null : element.Deserialize<T>(options) ?? throw new JsonException());
    }
}

public sealed record Device(string Id, string Kind, string Name, long CreatedAt, long LastSeenAt, bool Current);

public sealed record PhoneStatus(bool Online, long? LastSeenAt = null);

internal sealed record DevicesResponse(int Epoch);

internal sealed record User(string Id, string Email);

internal sealed record Session(string AccessToken, string RefreshToken, User User, Device Device)
{
    public override string ToString() => nameof(Session);
}

internal sealed record ClaimedPairing(Session Session, string PublicKey, string Wrapped);

internal sealed record CreatedPairing(string Id, string PollToken, long ExpiresAt)
{
    public override string ToString() => nameof(CreatedPairing);
}

internal sealed record DeviceKey(int Epoch, string PublicKey, string Wrapped);

internal sealed record ErrorBody(ErrorBody.Inner Error)
{
    internal sealed record Inner(string Code);
}

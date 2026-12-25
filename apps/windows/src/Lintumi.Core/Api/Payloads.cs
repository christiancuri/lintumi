using System.Text.Json.Serialization;

namespace Lintumi.Core;

// What the envelopes hold. ToString shows none of it, in case it ends in a log.

public sealed record Attachment(string Id, string Mime, string Name, long Size)
{
    [JsonIgnore]
    public bool IsImage => Mime.StartsWith("image/", StringComparison.OrdinalIgnoreCase);

    public override string ToString() => nameof(Attachment);
}

public sealed record MessagePayload
{
    public required ValueList<string> Addresses { get; init; }

    public string? From { get; init; }

    public required string Body { get; init; }

    /// <summary>The slot it was in: see <see cref="SimId"/>.</summary>
    public int? Sim { get; init; }

    /// <summary>The record of the line. Phones up to 0.3.0 leave it out.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SimId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CommandId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ValueList<Attachment>? Attachments { get; init; }

    public override string ToString() => nameof(MessagePayload);
}

public sealed record ContactPayload(string Address, string Name)
{
    public override string ToString() => nameof(ContactPayload);
}

/// <summary>A line of the phone. See <see cref="PhoneLine"/>.</summary>
public sealed record SimPayload(int? Slot, string? Label, string? Carrier, string? Number, SimColor Color)
{
    public override string ToString() => nameof(SimPayload);
}

/// <summary>The contract wants <c>sim: null</c>, not a missing field.</summary>
/// <param name="SimId">The line to send with. It wins over <paramref name="Sim"/>, the slot it is in.</param>
public sealed record SendPayload(
    ValueList<string> Addresses, string Body, int? Sim = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SimId = null)
{
    public override string ToString() => nameof(SendPayload);
}

internal sealed record MarkReadPayload(string ConversationId, long UpTo);

/// <summary>One of the two.</summary>
public sealed record DeletePayload
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ValueList<string>? MessageIds { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ConversationId { get; init; }
}

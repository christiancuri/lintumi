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

    public int? Sim { get; init; }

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

/// <summary>The contract wants <c>sim: null</c>, not a missing field.</summary>
public sealed record SendPayload(ValueList<string> Addresses, string Body, int? Sim = null)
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

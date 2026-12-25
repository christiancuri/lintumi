namespace Lintumi.Core;

public enum DeliveryState
{
    WaitingServer,
    WaitingPhone,
    Sending,
    Sent,
    Delivered,
    Expired,
    Uncertain,
    Failed,
}

/// <summary>Where a text of the user is. It is never "sent" before the phone says so.</summary>
/// <param name="Code">Why it failed, when that is known: an <c>errorCode</c> of the contract.</param>
public sealed record Delivery(DeliveryState State, string? Code = null)
{
    public static Delivery WaitingServer { get; } = new(DeliveryState.WaitingServer);

    public static Delivery WaitingPhone { get; } = new(DeliveryState.WaitingPhone);

    public static Delivery Sending { get; } = new(DeliveryState.Sending);

    public static Delivery Sent { get; } = new(DeliveryState.Sent);

    public static Delivery Delivered { get; } = new(DeliveryState.Delivered);

    public static Delivery Expired { get; } = new(DeliveryState.Expired);

    public static Delivery Uncertain { get; } = new(DeliveryState.Uncertain);

    public bool NeedsAttention => State is DeliveryState.Failed or DeliveryState.Expired or DeliveryState.Uncertain;

    public static Delivery Failed(string? code = null) => new(DeliveryState.Failed, code);
}

/// <summary>One bubble: a message of the phone, or a command that has no message yet.</summary>
public sealed record ChatItem
{
    public required string Id { get; init; }

    public required string ConversationId { get; init; }

    public required DateTimeOffset Date { get; init; }

    /// <summary>Null for a text that came in.</summary>
    public Delivery? Delivery { get; init; }

    public required string Body { get; init; }

    public string? From { get; init; }

    /// <summary>The slot of its SIM, at the time.</summary>
    public int? Sim { get; init; }

    /// <summary>The id of its line. Null in what an older phone wrote.</summary>
    public string? SimId { get; init; }

    public ValueList<Attachment> Attachments { get; init; } = [];

    public string? Code { get; init; }

    public bool IsUnread { get; init; }

    /// <summary>The command behind it, while there is no message.</summary>
    public string? CommandId { get; init; }

    /// <summary>The command it came from, also once it is a message.</summary>
    public string? RequestId { get; init; }

    /// <summary>The phone was asked to delete it.</summary>
    public bool IsDeleting { get; init; }

    public bool IsIncoming => Delivery is null;

    public override string ToString() => $"ChatItem({Id})";
}

public sealed record Conversation
{
    public required string Id { get; init; }

    public required ValueList<string> Addresses { get; init; }

    /// <summary>Contact names, or null for the addresses without one.</summary>
    public required ValueList<string?> Names { get; init; }

    /// <summary>Oldest first.</summary>
    public required ValueList<ChatItem> Items { get; init; }

    public int Unread { get; init; }

    public bool IsArchived { get; init; }

    public bool IsDeleting { get; init; }

    public ChatItem? Last => Items.Count > 0 ? Items[^1] : null;

    public string? LastCode => Last?.Code;

    public bool IsGroup => Addresses.Count > 1;

    public bool CanReply => Addresses.Count > 0 && Addresses.All(Core.Addresses.CanReply);

    public bool IsPerson => Addresses.Count > 0 && Addresses.All(Core.Addresses.IsPhone);

    public bool IsKnown => Names.Any(name => name is not null);

    /// <summary>The newest text that says which SIM it used.</summary>
    public ChatItem? LastWithSim => Items.LastOrDefault(item => item.Sim is not null || item.SimId is not null);

    /// <summary>The SIM of the newest text that says which one it used.</summary>
    public int? Sim => Items.LastOrDefault(item => item.Sim is not null)?.Sim;

    public string Title => string.Join(", ", Addresses.Zip(Names, (address, name) => name ?? Core.Addresses.Format(address)));

    public override string ToString() => $"Conversation({Id})";
}

public sealed record Person(string Name, string Address)
{
    public override string ToString() => nameof(Person);
}

/// <summary>Everything the windows show, built in one pass from the decrypted records. It never changes: a new one replaces it.</summary>
public sealed partial record Inbox
{
    /// <summary>Newest first.</summary>
    public ValueList<Conversation> Conversations { get; init; } = [];

    /// <summary>By name.</summary>
    public ValueList<Person> People { get; init; } = [];

    /// <summary>A SIM 2 was seen: the choice is worth showing.</summary>
    public bool HasTwoSims { get; init; }

    /// <summary>The SIMs that the phone has or had. Those in it come first, by slot. Empty with a phone up to 0.3.0.</summary>
    public ValueList<PhoneLine> Lines { get; init; } = [];

    public IEnumerable<PhoneLine> LinesInPhone => Lines.Where(line => line.IsInPhone);

    public int Unread => Conversations.Sum(conversation => conversation.IsArchived ? 0 : conversation.Unread);

    public Conversation? Conversation(string? id) => Conversations.FirstOrDefault(conversation => conversation.Id == id);

    /// <summary>Texts with a code, newest first.</summary>
    public IReadOnlyList<ChatItem> Codes(DateTimeOffset since) =>
        [.. Conversations.SelectMany(conversation => conversation.Items).Where(item => item.Code is not null && item.Date >= since)
            .OrderByDescending(item => item.Date)];

    /// <summary>The conversation of these people, whatever way their numbers were typed.</summary>
    public Conversation? ConversationWith(IReadOnlyCollection<string> addresses)
    {
        var index = Find(Conversations.Select(conversation => conversation.Addresses), addresses);
        return index < 0 ? null : Conversations[index];
    }

    public PhoneLine? Line(string? id) => id is null ? null : Lines.FirstOrDefault(line => line.Id == id);

    public string NameOf(PhoneLine line) => line.Name(Lines);

    /// <summary>The line of a text. Null when there is nothing to tell apart: fewer than two lines are known.</summary>
    public LineMark? MarkOf(ChatItem item) => MarkOf(
        item.Sim, item.SimId, item.Delivery?.State is DeliveryState.WaitingServer or DeliveryState.WaitingPhone or DeliveryState.Sending);

    /// <param name="isGoing">Only then a slot says which line it is: the SIM in it may have changed since.</param>
    public LineMark? MarkOf(int? sim, string? simId, bool isGoing = false)
    {
        if (Lines.Count < 2)
        {
            return null;
        }

        var line = Line(simId) ?? (isGoing && sim is not null ? Lines.FirstOrDefault(line => line.Slot == sim) : null);
        return line is not null ? new LineMark(NameOf(line), line.Color)
            : sim is null ? null
            : new LineMark(PhoneLine.NameOf(sim), SimColor.Gray);
    }

    /// <summary>The lines in the phone that a failed text did not try.</summary>
    public IEnumerable<PhoneLine> OtherLines(ChatItem item) => Lines.Count < 2
        ? []
        : LinesInPhone.Where(line => Line(item.SimId) is { } used ? line.Id != used.Id : line.Slot != item.Sim);

    public string? NameOf(string address) => People.FirstOrDefault(person => person.Address == address)?.Name;

    public override string ToString() => $"Inbox({Conversations.Count})";

    /// <summary>The position of these addresses: the very same, or the only ones that may be them. -1 for none.</summary>
    private static int Find(IEnumerable<ValueList<string>> known, IReadOnlyCollection<string> addresses)
    {
        var all = known.ToList();
        var wanted = addresses.ToHashSet(StringComparer.Ordinal);
        var exact = all.FindIndex(wanted.SetEquals);
        if (exact >= 0)
        {
            return exact;
        }

        bool Fits(ValueList<string> candidate) =>
            candidate.Count == addresses.Count && addresses.All(typed => candidate.Any(address => Core.Addresses.MayBeSame(typed, address)));
        var match = all.FindIndex(Fits);
        return match >= 0 && all.FindIndex(match + 1, Fits) < 0 ? match : -1;
    }
}

/// <summary>A message after decryption.</summary>
public sealed record PlainMessage(Message Message, MessagePayload Payload);

/// <summary>A command after decryption. What <c>mark_read</c> says is not needed.</summary>
/// <param name="IsLocal">The server does not have it yet.</param>
public sealed record PlainCommand(Command Command, bool IsLocal = false, SendPayload? Send = null, DeletePayload? Delete = null);

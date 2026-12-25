namespace Lintumi.Core;

/// <summary>What the windows ask for. The sync engine does it for real, the demo pretends. Safe to call from any thread.</summary>
public interface IMessaging
{
    /// <summary>Hands a text to the phone. Returns the id of the command.</summary>
    /// <param name="simId">The line, which is in the slot <paramref name="sim"/>.</param>
    Task<string> SendAsync(IReadOnlyList<string> addresses, string body, int? sim, string? simId = null);

    /// <summary>Takes back a text that the phone does not have yet.</summary>
    Task CancelAsync(string commandId);

    /// <summary>Forgets a text that was not sent.</summary>
    Task DismissAsync(string commandId);

    Task MarkReadAsync(string conversationId);

    Task DeleteConversationAsync(string conversationId);

    Task DeleteMessageAsync(string messageId);

    Task SetArchivedAsync(bool archived, string conversationId);

    Task<byte[]> AttachmentAsync(string attachmentId);
}

public abstract record SyncEvent
{
    private SyncEvent()
    {
    }

    public sealed record InboxChanged(Inbox Inbox) : SyncEvent;

    public sealed record PhoneChanged(PhoneStatus Phone) : SyncEvent;

    public sealed record Connected(bool IsConnected) : SyncEvent;

    public sealed record Synced(DateTimeOffset At) : SyncEvent;

    /// <summary>A text that just came in, with the name of who sent it.</summary>
    public sealed record Arrived(ChatItem Item, string Sender) : SyncEvent
    {
        /// <summary>Without the name, in case it ends in a log.</summary>
        public override string ToString() => $"Arrived({Item.Id})";
    }

    /// <summary>Unread texts that came while this PC was away, by id.</summary>
    public sealed record Missed(ValueList<string> Ids) : SyncEvent;

    /// <summary>
    /// The server gave a key that may not be the phone's. It is not used, and only linking again helps. False once a good
    /// one is accepted.
    /// </summary>
    public sealed record KeyRefused(bool IsRefused) : SyncEvent;

    /// <summary>The phone unlinked this PC. Everything here is already gone.</summary>
    public sealed record Ended : SyncEvent;
}

using Lintumi.Core;
using Lintumi.Desktop.Notifications;

namespace Lintumi.Desktop;

// The notifications of Windows, for the texts that do not get our card.
public sealed partial class AppModel
{
    /// <summary>Started by a click, the app needs a moment to read its records.</summary>
    private static readonly TimeSpan LoadTime = TimeSpan.FromSeconds(10);

    /// <summary>The conversation of each notification, by text.</summary>
    private readonly Dictionary<string, string> _notified = new(StringComparer.Ordinal);

    /// <summary>The conversation of each "Not sent", by tag.</summary>
    private readonly Dictionary<string, string> _notSent = new(StringComparer.Ordinal);

    /// <summary>The conversation of each answer from a notification that is on its way, by command.</summary>
    private readonly Dictionary<string, string> _replies = new(StringComparer.Ordinal);
    private readonly HashSet<string> _missed = new(StringComparer.Ordinal);
    private bool _hasSummary;
    private TaskCompletionSource _loaded = new();

    public INotifications Notifications => _services.Notifications;

    private NotificationChoices Choices =>
        new(Preferences.NotifiesTexts, Preferences.ShowsTextInNotifications, Preferences.PlaysNotificationSound);

    /// <summary>What the user did with a notification.</summary>
    /// <param name="words">What was written in its field.</param>
    public async Task ActAsync(NotificationAction action, string words = "")
    {
        ArgumentNullException.ThrowIfNull(action);
        if (action.Verb == NotificationVerb.Open)
        {
            _services.Shell.ShowMain();
        }

        if (action.Conversation is not { } id)
        {
            return;
        }

        if (Phase == AppPhase.Linked)
        {
            await Task.WhenAny(_loaded.Task, Task.Delay(LoadTime, _services.Time, _stopped.Token));
        }

        var conversation = Inbox.Conversation(id);
        switch (action.Verb)
        {
            case NotificationVerb.Reply:
                await ReplyAsync(id, conversation, action.Message, words.Trim());
                break;
            case NotificationVerb.Read when conversation is not null:
                MarkRead(id);
                break;
            case NotificationVerb.Open when conversation is not null:
                Open(conversation);
                break;
        }
    }

    private bool IsOnScreen(string conversation) => IsWindowActive && !IsWritingNew && Selection == conversation;

    private async Task ReplyAsync(string id, Conversation? conversation, string? message, string words)
    {
        if (words.Length == 0)
        {
            return;
        }

        var answered = conversation?.Items.FirstOrDefault(item => item.Id == message);
        if (conversation is null || await SendAsync(conversation.Addresses, words, conversation, conversation.Title, answered) is not { } command)
        {
            var draft = _drafts.GetValueOrDefault(id, "");
            PutDraft(id, draft.Length == 0 ? words : draft + "\n" + words);
            ShowNotSent(id, message ?? id, conversation?.Title ?? "", words);
            return;
        }

        _replies[command] = id;
        FollowReplies();
        MarkRead(id);
    }

    /// <summary>For a text without our card.</summary>
    private void Notify(ChatItem item, string sender, bool hasSound)
    {
        // It may have been read since it was announced.
        if (Inbox.Conversation(item.ConversationId) is { } conversation && conversation.Items.FirstOrDefault(known => known.Id == item.Id) is { } now
            && NotificationRule.Notifies(now, Choices, hasCard: false, IsOnScreen(conversation.Id)))
        {
            _notified[now.Id] = conversation.Id;
            Notifications.Show(NotificationRule.Of(now, sender, Inbox.MarkOf(now), conversation.CanReply, Choices, T, hasSound));
        }
    }

    private void NotifyMissed(IEnumerable<string> ids)
    {
        _missed.UnionWith(ids);
        var count = Inbox.Conversations.Where(conversation => !IsOnScreen(conversation.Id)).SelectMany(conversation => conversation.Items)
            .Count(item => _missed.Contains(item.Id) && NotificationRule.Notifies(item, Choices, hasCard: false, isOnScreen: false));
        if (count > 0)
        {
            _hasSummary = true;
            Notifications.Show(NotificationRule.Missed(count, Choices, T));
        }
    }

    private void ShowNotSent(string conversation, string tag, string name, string words)
    {
        var notification = NotificationRule.NotSent(conversation, tag, name, words, Choices, T);
        _notSent[notification.Tag] = conversation;
        Notifications.Show(notification);
    }

    /// <summary>What an earlier run left in the notification center is looked after too.</summary>
    private async Task RecallAsync()
    {
        foreach (var (group, tag) in await Notifications.ShownAsync())
        {
            if (group == NotificationRule.Summary)
            {
                _hasSummary = true;
            }
            else
            {
                (NotificationRule.IsNotSent(tag) ? _notSent : _notified).TryAdd(tag, group);
            }
        }

        TidyNotifications();
    }

    /// <summary>Takes away those of texts that were read or deleted, here or on the phone.</summary>
    private void TidyNotifications()
    {
        if (!_loaded.Task.IsCompleted)
        {
            return;
        }

        foreach (var (tag, conversation) in _notSent.Where(pair => IsOnScreen(pair.Value)).ToList())
        {
            _notSent.Remove(tag);
            Notifications.Remove(conversation, tag);
        }

        if (_notified.Count == 0 && _missed.Count == 0 && !_hasSummary)
        {
            return;
        }

        var unread = Inbox.Conversations.SelectMany(conversation => conversation.Items).Where(item => item is { IsUnread: true, IsDeleting: false })
            .Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var (message, conversation) in _notified.Where(pair => !unread.Contains(pair.Key)).ToList())
        {
            _notified.Remove(message);
            Notifications.Remove(conversation, message);
        }

        // The texts of a summary from an earlier run are not known: it goes when nothing is unread.
        var isKnown = _missed.Count > 0;
        _missed.IntersectWith(unread);
        if (_hasSummary && (isKnown ? _missed.Count == 0 : unread.Count == 0))
        {
            _hasSummary = false;
            Notifications.Remove(NotificationRule.Summary, NotificationRule.Summary);
        }
    }

    /// <summary>An answer from a notification that fails later says so in another one.</summary>
    private void FollowReplies()
    {
        foreach (var (command, id) in _replies.ToList())
        {
            var conversation = Inbox.Conversation(id);
            var item = conversation?.Items.FirstOrDefault(item => item.RequestId == command);
            if (item is null or { Delivery: { NeedsAttention: false, State: not DeliveryState.Delivered } })
            {
                continue; // On its way, or the next inbox has it.
            }

            _replies.Remove(command);
            if (item.Delivery?.NeedsAttention == true && !IsOnScreen(id))
            {
                ShowNotSent(id, command, conversation!.Title, item.Body);
            }
        }
    }

    private void ForgetNotifications()
    {
        _notified.Clear();
        _notSent.Clear();
        _replies.Clear();
        _missed.Clear();
        _hasSummary = false;
        _loaded = new();
        Notifications.RemoveAll();
    }
}

using Lintumi.Core;
using Lintumi.Desktop.Localization;

namespace Lintumi.Desktop.Notifications;

/// <summary>What the user chose about them.</summary>
public sealed record NotificationChoices(bool Notifies = true, bool ShowsText = true, bool PlaysSound = true);

/// <summary>When a text gets a notification of Windows, and what it says. The same as on the Mac.</summary>
public static class NotificationRule
{
    /// <summary>The group and the tag of the one that counts texts.</summary>
    public const string Summary = "missed";

    private const string FailedPrefix = "failed:";

    /// <summary>Windows takes 5 KB for the whole notification, and shows four lines.</summary>
    private const int LongestBody = 500;

    /// <param name="hasCard">Our own card shows it.</param>
    /// <param name="isOnScreen">Its conversation is open in the window in front.</param>
    public static bool Notifies(ChatItem item, NotificationChoices choices, bool hasCard, bool isOnScreen) =>
        choices.Notifies && !hasCard && !isOnScreen && item is { IsIncoming: true, IsUnread: true, IsDeleting: false };

    /// <param name="hasSound">Something else is heard for this text already.</param>
    public static TextNotification Of(
        ChatItem item, string sender, LineMark? line, bool canReply, NotificationChoices choices, Strings t, bool hasSound = false)
    {
        var plain = new TextNotification(
            item.ConversationId, item.Id, t["New text"], CanMarkRead: true, IsSilent: hasSound || !choices.PlaysSound);
        return !choices.ShowsText ? plain : plain with
        {
            Title = sender,
            Line = line?.Name,
            Body = Short(item.Body.Trim() is { Length: > 0 } words ? words
                : t[item.Attachments is [var file, ..] && file.Mime.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ? "Photo" : "Attachment"]),
            CanReply = canReply,
        };
    }

    /// <summary>One for all the texts that came while the PC was away.</summary>
    public static TextNotification Missed(int count, NotificationChoices choices, Strings t) =>
        new(Summary, Summary, t.NewTexts(count), IsSilent: !choices.PlaysSound);

    /// <summary>For an answer written in a notification, which nobody may be looking for in the window.</summary>
    public static TextNotification NotSent(string conversation, string tag, string name, string words, NotificationChoices choices, Strings t)
    {
        var plain = new TextNotification(conversation, FailedPrefix + tag, t["Not sent"], IsSilent: !choices.PlaysSound);
        return choices.ShowsText ? plain with { Line = name.Length > 0 ? name : null, Body = Short(words) } : plain;
    }

    public static bool IsNotSent(string tag) => tag.StartsWith(FailedPrefix, StringComparison.Ordinal);

    private static string Short(string text)
    {
        if (text.Length <= LongestBody)
        {
            return text;
        }

        var end = char.IsHighSurrogate(text[LongestBody - 1]) ? LongestBody - 1 : LongestBody;
        return text[..end] + "…";
    }
}

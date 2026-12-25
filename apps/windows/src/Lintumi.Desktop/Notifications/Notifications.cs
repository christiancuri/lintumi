namespace Lintumi.Desktop.Notifications;

public enum NotificationAccess
{
    Allowed,

    /// <summary>The user, or who runs the PC, turned them off in Windows.</summary>
    Refused,

    /// <summary>This Windows has none for the app.</summary>
    Unavailable,
}

/// <summary>What a notification of Windows says and offers.</summary>
/// <param name="Group">The conversation.</param>
/// <param name="Tag">The text. Another with the same tag and group takes its place.</param>
/// <param name="Line">The SIM it came to, when there is more than one.</param>
public sealed record TextNotification(
    string Group, string Tag, string Title, string? Line = null, string? Body = null, bool CanReply = false, bool CanMarkRead = false,
    bool IsSilent = false)
{
    /// <summary>Without the words, in case it ends in a log.</summary>
    public override string ToString() => nameof(TextNotification);
}

/// <summary>The notifications of Windows. Nothing here throws: a text is in the app whatever happens to its notification.</summary>
public interface INotifications
{
    NotificationAccess Access { get; }

    void Show(TextNotification notification);

    void Remove(string group, string tag);

    void RemoveAll();

    /// <summary>What is still in the notification center, also from before the app started.</summary>
    Task<IReadOnlyList<(string Group, string Tag)>> ShownAsync();

    void OpenSystemSettings();
}

public enum NotificationVerb
{
    Open,
    Reply,
    Read,
}

/// <summary>What the user did with a notification. It goes through Windows as text.</summary>
/// <param name="Conversation">Null for the one that only counts texts.</param>
public sealed record NotificationAction(NotificationVerb Verb, string? Conversation = null, string? Message = null)
{
    public string Text => $"{Verb}/{Uri.EscapeDataString(Conversation ?? "")}/{Uri.EscapeDataString(Message ?? "")}";

    /// <summary>Anything odd only opens the app.</summary>
    public static NotificationAction Parse(string? text)
    {
        var parts = (text ?? "").Split('/');
        return parts.Length == 3 && Enum.TryParse<NotificationVerb>(parts[0], out var verb) && Enum.IsDefined(verb)
            ? new(verb, Part(parts[1]), Part(parts[2]))
            : new(NotificationVerb.Open);
    }

    public override string ToString() => $"NotificationAction({Verb})";

    private static string? Part(string text) => text.Length == 0 ? null : Uri.UnescapeDataString(text);
}

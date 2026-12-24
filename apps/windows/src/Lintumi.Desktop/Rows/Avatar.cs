using Lintumi.Core;

namespace Lintumi.Desktop.Rows;

public enum AvatarTone
{
    Pink,
    Blue,
    Olive,
    Teal,
    Grey,
    Code,
}

/// <summary>The circle of a conversation or a person: two letters, a count or a sign, and a color.</summary>
public sealed record Avatar(string Text, AvatarTone Tone)
{
    public static Avatar For(Conversation conversation)
    {
        ArgumentNullException.ThrowIfNull(conversation);
        if (conversation.IsGroup)
        {
            return new Avatar(conversation.Addresses.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), AvatarTone.Grey);
        }

        if (conversation.LastCode is not null)
        {
            return new Avatar("#", conversation.Unread > 0 ? AvatarTone.Code : AvatarTone.Grey);
        }

        var initials = conversation.IsKnown || !conversation.CanReply ? Addresses.Initials(conversation.Title) : null;
        return new Avatar(initials ?? "?", initials is not null && conversation.IsPerson ? ToneOf(conversation.Title) : AvatarTone.Grey);
    }

    public static Avatar For(string name) =>
        Addresses.Initials(name) is { } initials ? new Avatar(initials, ToneOf(name)) : new Avatar("?", AvatarTone.Grey);

    /// <summary>The same sum as the phone, so that a person has one color everywhere.</summary>
    internal static AvatarTone ToneOf(string name)
    {
        var hash = name.Aggregate(0, (sum, unit) => unchecked((sum * 31) + unit));
        return (AvatarTone)(((hash % 4) + 4) % 4);
    }
}

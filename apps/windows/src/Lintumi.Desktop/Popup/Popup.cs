namespace Lintumi.Desktop.Popup;

/// <summary>What the card over other apps says: a code, a sign-in link, or a word about a text that waits.</summary>
/// <param name="Source">Who it is from, or the explanation.</param>
public abstract record PopupContent(string Source)
{
    /// <summary>For a card that only confirms a click.</summary>
    public static readonly TimeSpan Glance = TimeSpan.FromSeconds(3);

    public sealed record Code(string Value, string Source) : PopupContent(Source);

    public sealed record Copied(string Source) : PopupContent(Source);

    public sealed record Link(Uri Url, string Source) : PopupContent(Source);

    public sealed record Waiting(string Source) : PopupContent(Source);

    public override string ToString() => GetType().Name;
}

public interface IPopup
{
    /// <summary>Shows a card in place of the one before it, without taking the focus.</summary>
    /// <param name="action">What the button of the card does.</param>
    /// <param name="duration">Null for the usual time.</param>
    void Show(PopupContent content, Action? action = null, TimeSpan? duration = null);

    void Dismiss();
}

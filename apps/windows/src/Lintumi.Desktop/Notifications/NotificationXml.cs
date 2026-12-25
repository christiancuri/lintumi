using System.Xml;
using System.Xml.Linq;
using Lintumi.Desktop.Localization;

namespace Lintumi.Desktop.Notifications;

/// <summary>A notification in the language of Windows: learn.microsoft.com, "App notification content".</summary>
public static class NotificationXml
{
    /// <summary>The name of the reply field.</summary>
    public const string ReplyField = "reply";

    public static string Of(TextNotification notification, Strings t)
    {
        ArgumentNullException.ThrowIfNull(notification);
        ArgumentNullException.ThrowIfNull(t);
        var isSummary = notification.Group == NotificationRule.Summary;
        string Act(NotificationVerb verb) =>
            (isSummary ? new NotificationAction(verb) : new NotificationAction(verb, notification.Group, notification.Tag)).Text;

        var actions = new XElement("actions");
        if (notification.CanReply)
        {
            actions.Add(
                new XElement("input", new XAttribute("id", ReplyField), new XAttribute("type", "text"), new XAttribute("placeHolderContent", t["Message"])),
                new XElement("action", new XAttribute("content", t["Reply"]), new XAttribute("arguments", Act(NotificationVerb.Reply)), new XAttribute("hint-inputId", ReplyField)));
        }

        if (notification.CanMarkRead)
        {
            actions.Add(new XElement("action", new XAttribute("content", t["Mark as read"]), new XAttribute("arguments", Act(NotificationVerb.Read))));
        }

        var words = new[] { notification.Title, notification.Body }.OfType<string>().Where(text => text.Length > 0)
            .Select(text => new XElement("text", Clean(text)));
        // Below, in small letters: a closed notification only has room for two lines, and the words matter more.
        var line = notification.Line is { Length: > 0 } name ? new XElement("text", new XAttribute("placement", "attribution"), Clean(name)) : null;
        return new XElement(
            "toast",
            new XAttribute("launch", Act(NotificationVerb.Open)),
            new XElement(
                "visual",
                new XElement("binding", new XAttribute("template", "ToastGeneric"), words, line)),
            actions.HasElements ? actions : null,
            notification.IsSilent ? new XElement("audio", new XAttribute("silent", "true")) : null).ToString(SaveOptions.DisableFormatting);
    }

    /// <summary>A text may have characters that XML does not take.</summary>
    private static string Clean(string text) => string.Concat(text.EnumerateRunes()
        .Where(rune => !rune.IsBmp || XmlConvert.IsXmlChar((char)rune.Value)).Select(rune => rune.ToString()));
}

using System.Globalization;
using Lintumi.Core;
using Lintumi.Desktop.Localization;
using Lintumi.Desktop.ViewModels;

namespace Lintumi.Desktop.Rows;

/// <summary>Turns the inbox into the lines of the lists, with every text ready to draw.</summary>
public sealed class RowBuilder(AppModel model)
{
    private static readonly TimeSpan CodesOnScreen = TimeSpan.FromDays(30);
    private static readonly TimeSpan RecentCodes = TimeSpan.FromDays(1);

    private Strings T => model.T;

    // The list column

    public IReadOnlyList<RowContent> List(DateTimeOffset now) => model.Section switch
    {
        AppSection.Messages => Conversations(model.Inbox.Hits(model.Filter, query: model.Query)),
        AppSection.Archive => Conversations(model.Inbox.Hits(InboxFilter.All, archived: true, query: model.Query)),
        AppSection.Codes => Codes(now),
        _ => [.. People(model.Query)],
    };

    /// <summary>Codes of the last day: the number beside "Codes".</summary>
    public int RecentCodeCount(DateTimeOffset now) => model.Inbox.Codes(now - RecentCodes).Count;

    public IEnumerable<PersonRow> People(string query) => model.Inbox.PeopleMatching(query).Select(Person);

    public static PersonRow Person(Person person)
    {
        ArgumentNullException.ThrowIfNull(person);
        return new PersonRow(person.Address, Avatar.For(person.Name), person.Name, Addresses.Format(person.Address), person);
    }

    // The tray panel

    public IReadOnlyList<CodeRow> PanelCodes(DateTimeOffset now) => [.. model.Inbox.Codes(now - RecentCodes).Take(2).Select(Code)];

    public IReadOnlyList<ConversationRow> PanelConversations(bool hasCodes) =>
        [.. model.Inbox.Hits(InboxFilter.All).Where(hit => hit.Conversation.LastCode is null).Take(hasCodes ? 3 : 6).Select(Conversation)];

    // The open conversation

    public IReadOnlyList<RowContent> Thread(Conversation conversation)
    {
        ArgumentNullException.ThrowIfNull(conversation);
        var rows = new List<RowContent>(conversation.Items.Count + 8);
        DateTime? day = null;
        foreach (var item in conversation.Items)
        {
            var date = model.Times.Local(item.Date).Date;
            if (day != date)
            {
                day = date;
                rows.Add(new DayRow(string.Create(CultureInfo.InvariantCulture, $"day:{date:yyyyMMdd}"), model.Times.Day(item.Date)));
            }

            rows.Add(Bubble(conversation, item));
        }

        if (conversation.Last is { Code: { } code } last)
        {
            rows.Add(new CodeCardRow("code:" + last.Id, last, CodeDetector.Display(code), model.CopiedId == last.Id));
        }

        return rows;
    }

    public string Subtitle(Conversation conversation)
    {
        ArgumentNullException.ThrowIfNull(conversation);
        if (conversation.IsDeleting)
        {
            return T["Waiting for the phone to delete it"];
        }

        if (conversation.IsGroup)
        {
            return T.People(conversation.Addresses.Count);
        }

        return conversation.Addresses is not [var address, ..] ? ""
            : Addresses.IsShortCode(address) ? T.Format("Short code {0}", address)
            : !conversation.CanReply ? (conversation.IsKnown ? address : "")
            : conversation.IsKnown ? Addresses.Format(address)
            : T["Not in your contacts"];
    }

    private List<RowContent> Conversations(IReadOnlyList<SearchHit> hits) => [.. hits.Select(Conversation)];

    private ConversationRow Conversation(SearchHit hit)
    {
        var conversation = hit.Conversation;
        var item = hit.Item ?? conversation.Last;
        var date = item is null ? "" : model.Times.Brief(item.Date);
        var preview = item is null ? "" : Preview(item);
        var problem = hit.Item is null && conversation.Last?.Delivery is { } delivery ? ProblemOf(delivery) : Problem.None;
        var isUnread = conversation.Unread > 0;
        return new ConversationRow(
            conversation.Id, Avatar.For(conversation), conversation.Title, date, preview,
            hit.Item is null && conversation.LastCode is { } code ? CodeDetector.Display(code) : null,
            problem, isUnread, conversation.IsDeleting,
            string.Join(", ", new[] { conversation.Title, isUnread ? T["Unread"] : "", preview, date }.Where(part => part.Length > 0)));
    }

    private static Problem ProblemOf(Delivery delivery) =>
        delivery.NeedsAttention ? Problem.Attention
        : delivery.State is DeliveryState.Sent or DeliveryState.Delivered ? Problem.None
        : Problem.Waiting;

    private string Preview(ChatItem item)
    {
        var text = item.Body.Length > 0 ? item.Body.ReplaceLineEndings(" ")
            : item.Attachments is [var attachment, ..] ? KindOf(attachment)
            : "";
        return item.IsIncoming ? text : T.Format("You: {0}", text);
    }

    private string KindOf(Attachment attachment) => T[attachment.Mime.Split('/')[0].ToLowerInvariant() switch
    {
        "image" => "Photo",
        "video" => "Video",
        "audio" => "Audio",
        _ => "File",
    }];

    private List<RowContent> Codes(DateTimeOffset now)
    {
        var query = model.Query.Trim();
        return
        [
            .. model.Inbox.Codes(now - CodesOnScreen)
                .Where(item => query.Length == 0 || Matches(TitleOf(item), query) || Matches(item.Body, query))
                .Select(Code),
        ];
    }

    private CodeRow Code(ChatItem item)
    {
        var sender = TitleOf(item);
        return new CodeRow(
            item.Id, item.ConversationId, $"{sender}, {model.Times.Brief(item.Date)}", CodeDetector.Display(item.Code ?? ""),
            model.CopiedId == item.Id, T.Format("Copy the code from {0}", sender));
    }

    /// <summary>Ignores case and accents, as the search of the conversations.</summary>
    private static bool Matches(string text, string query) =>
        CultureInfo.InvariantCulture.CompareInfo.IndexOf(text, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

    private string TitleOf(ChatItem item) => model.Inbox.Conversation(item.ConversationId)?.Title ?? "";

    private BubbleRow Bubble(Conversation conversation, ChatItem item)
    {
        var state = item.Delivery?.State;
        var needsAttention = item.Delivery?.NeedsAttention == true;
        var isWaiting = state is DeliveryState.WaitingServer or DeliveryState.WaitingPhone or DeliveryState.Sending;
        var sender = conversation.IsGroup && item is { IsIncoming: true, From: { } from }
            ? model.Inbox.NameOf(from) ?? Addresses.Format(from)
            : null;
        var caption = Caption(item, isLast: ReferenceEquals(item, conversation.Last));
        var date = model.Times.Full(item.Date);
        var text = item.Body.Length > 0 ? item.Body : string.Join(", ", item.Attachments.Select(KindOf));
        return new BubbleRow(
            item.Id, item, sender, caption, needsAttention ? Problem.Attention : isWaiting ? Problem.Waiting : Problem.None,
            CanRetry: needsAttention && item.Attachments.Count == 0,
            CanRemove: needsAttention && item.CommandId is not null,
            CanCancel: state is DeliveryState.WaitingServer or DeliveryState.WaitingPhone,
            date,
            string.Join(", ", new[] { item.IsIncoming ? sender ?? conversation.Title : "", item.IsIncoming ? text : T.Format("You: {0}", text), date, caption ?? "" }
                .Where(part => part.Length > 0)));
    }

    private string? Caption(ChatItem item, bool isLast)
    {
        if (item.IsDeleting)
        {
            return T["Waiting for the phone to delete it"];
        }

        return item.Delivery?.State switch
        {
            DeliveryState.WaitingServer => T["Waiting for the connection"],
            DeliveryState.WaitingPhone => T[model.Phone?.Online == true ? "Waiting for the phone" : "Goes out when your phone is back"],
            DeliveryState.Sending => T["Sending"],
            DeliveryState.Sent when isLast => T["Sent"],
            DeliveryState.Delivered when isLast => T["Delivered"],
            DeliveryState.Failed => T["Not sent"],
            DeliveryState.Expired => T["Not sent: your phone was away for too long"],
            DeliveryState.Uncertain => T["May not have been sent. Check your phone"],
            _ => null,
        };
    }
}

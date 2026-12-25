using System.Collections.Concurrent;
using System.Globalization;

namespace Lintumi.Core;

public sealed partial record Inbox
{
    private const CompareOptions NameOrder = CompareOptions.IgnoreCase | CompareOptions.NumericOrdering;

    /// <summary>The server removes a command after this long, and does not say so.</summary>
    private static readonly TimeSpan CommandKept = TimeSpan.FromDays(7);

    /// <summary><paramref name="readUpTo"/> and <paramref name="archivedAt"/> are by conversation id.</summary>
    /// <param name="commands">Oldest first.</param>
    public static Inbox Build(
        IEnumerable<PlainMessage> messages,
        IEnumerable<Person> people,
        IReadOnlyList<PlainCommand> commands,
        IReadOnlyDictionary<string, long>? readUpTo = null,
        IReadOnlyDictionary<string, long>? archivedAt = null,
        IEnumerable<string>? deletedIds = null,
        DateTimeOffset? now = null,
        IEnumerable<PhoneLine>? lines = null)
    {
        var removedBefore = ((now ?? DateTimeOffset.UtcNow) - CommandKept).ToUnixTimeMilliseconds();
        var sortedPeople = people.OrderBy(person => person.Name, Comparer<string>.Create(CompareNames))
            .ThenBy(person => person.Address, StringComparer.Ordinal).ToValueList();
        var builder = new Builder(sortedPeople, [.. commands.Select(plain => Settled(plain, removedBefore))], deletedIds ?? []);
        builder.AddMessages(messages, readUpTo);
        builder.AddCommands();
        return new Inbox
        {
            Conversations = builder.Finish(archivedAt),
            People = sortedPeople,
            HasTwoSims = builder.HasTwoSims,
            Lines = (lines ?? []).OrderBy(line => line.Slot ?? int.MaxValue).ThenBy(line => line.Id, StringComparer.Ordinal).ToValueList(),
        };
    }

    private static int CompareNames(string? a, string? b) => CultureInfo.CurrentCulture.CompareInfo.Compare(a, b, NameOrder);

    /// <summary>Nobody will say how a command ended once the server has removed it.</summary>
    private static PlainCommand Settled(PlainCommand plain, long removedBefore) =>
        plain.Command.State.IsActive() && plain.Command.CreatedAt < removedBefore
            ? plain with
            {
                Command = plain.Command with { State = plain.Command.State == CommandState.Queued ? CommandState.Expired : CommandState.Uncertain },
            }
            : plain;

    private sealed record Draft(string Id, ValueList<string> Addresses, List<ChatItem> Items, bool IsDeleting = false);

    private sealed class Builder
    {
        private readonly IReadOnlyList<PlainCommand> _commands;
        private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);
        private readonly List<Draft> _drafts = [];
        private readonly HashSet<string> _done;
        private readonly HashSet<string> _failed = new(StringComparer.Ordinal);
        private readonly HashSet<string> _unknown = new(StringComparer.Ordinal);
        private readonly HashSet<string> _deletingMessages = new(StringComparer.Ordinal);
        private readonly HashSet<string> _deletingConversations = new(StringComparer.Ordinal);

        public Builder(IEnumerable<Person> people, IReadOnlyList<PlainCommand> commands, IEnumerable<string> deletedIds)
        {
            _commands = commands;
            _done = new(deletedIds, StringComparer.Ordinal);
            foreach (var person in people)
            {
                _names.TryAdd(person.Address, person.Name);
            }

            foreach (var plain in commands)
            {
                if (plain.Command.State == CommandState.Failed)
                {
                    Add(_failed, plain.Command.Id);
                    Add(_failed, plain.Command.MessageId);
                }
                else if (plain.Command.State is CommandState.Uncertain or CommandState.Expired)
                {
                    Add(_unknown, plain.Command.Id);
                    Add(_unknown, plain.Command.MessageId);
                }
                else if (plain.Command.State.IsActive() && plain.Delete is { } delete)
                {
                    _deletingMessages.UnionWith(delete.MessageIds ?? []);
                    Add(_deletingConversations, delete.ConversationId);
                }
            }
        }

        public bool HasTwoSims { get; private set; }

        public void AddMessages(IEnumerable<PlainMessage> messages, IReadOnlyDictionary<string, long>? readUpTo)
        {
            foreach (var group in messages.GroupBy(plain => plain.Message.ConversationId, StringComparer.Ordinal))
            {
                var read = readUpTo?.GetValueOrDefault(group.Key) ?? 0;
                var sorted = group.OrderBy(plain => plain.Message.At).ThenBy(plain => plain.Message.Seq).ToList();
                foreach (var plain in sorted)
                {
                    Add(_done, plain.Message.Id);
                    Add(_done, plain.Payload.CommandId);
                    HasTwoSims |= plain.Payload.Sim == 2;
                }

                _drafts.Add(new(
                    group.Key,
                    sorted[^1].Payload.Addresses,
                    [.. sorted.Select(plain => Item(plain, read))],
                    _deletingConversations.Contains(group.Key)));
            }
        }

        /// <summary>Shows the texts being sent, until the phone's own record of them arrives.</summary>
        public void AddCommands()
        {
            foreach (var plain in _commands)
            {
                var command = plain.Command;
                if (plain.Send is not { } send || _done.Contains(command.Id) || (command.MessageId is { } message && _done.Contains(message))
                    || command is { State: CommandState.Failed, ErrorCode: "cancelled" })
                {
                    continue;
                }

                HasTwoSims |= send.Sim == 2;
                var index = Find(_drafts.Select(draft => draft.Addresses), send.Addresses);
                if (index < 0)
                {
                    index = _drafts.Count;
                    _drafts.Add(new("new:" + string.Join(',', send.Addresses.Order(StringComparer.Ordinal)), send.Addresses, []));
                }

                _drafts[index].Items.Add(new ChatItem
                {
                    Id = command.Id,
                    ConversationId = _drafts[index].Id,
                    Date = UnixTime.FromMilliseconds(command.CreatedAt),
                    Delivery = DeliveryOf(plain),
                    Body = send.Body,
                    Sim = send.Sim,
                    SimId = send.SimId,
                    CommandId = command.Id,
                    RequestId = command.Id,
                });
            }
        }

        public ValueList<Conversation> Finish(IReadOnlyDictionary<string, long>? archivedAt) =>
            _drafts.Select(draft =>
            {
                var items = draft.Items.OrderBy(item => item.Date).ToValueList();
                return new Conversation
                {
                    Id = draft.Id,
                    Addresses = draft.Addresses,
                    Names = draft.Addresses.Select(address => _names.GetValueOrDefault(address)).ToValueList(),
                    Items = items,
                    Unread = items.Count(item => item.IsUnread),
                    // Anything new brings it back.
                    IsArchived = archivedAt is not null && archivedAt.TryGetValue(draft.Id, out var archived)
                        && items[^1].Date.ToUnixTimeMilliseconds() <= archived,
                    IsDeleting = draft.IsDeleting,
                };
            }).OrderByDescending(conversation => conversation.Last!.Date).ThenByDescending(conversation => conversation.Id, StringComparer.Ordinal)
                .ToValueList();

        private ChatItem Item(PlainMessage plain, long readUpTo)
        {
            var (message, payload) = plain;
            var isIncoming = message.Direction == Direction.Incoming;
            var delivery = isIncoming ? null : DeliveryOf(message.Status);
            // The failure may come before the phone's record of the text says so.
            if (delivery?.State is DeliveryState.Sending or DeliveryState.Sent
                && (_failed.Contains(message.Id) || (payload.CommandId is { } command && _failed.Contains(command))))
            {
                delivery = Delivery.Failed();
            }

            // It did start, as it has a message, but nobody knows how it ended.
            if (delivery?.State is DeliveryState.Sending
                && (_unknown.Contains(message.Id) || (payload.CommandId is { } sent && _unknown.Contains(sent))))
            {
                delivery = Delivery.Uncertain;
            }

            return new ChatItem
            {
                Id = message.Id,
                ConversationId = message.ConversationId,
                Date = UnixTime.FromMilliseconds(message.At),
                Delivery = delivery,
                Body = payload.Body,
                From = payload.From,
                Sim = payload.Sim,
                SimId = payload.SimId,
                Attachments = payload.Attachments ?? [],
                Code = isIncoming ? CodeCache.Find(message.Id, payload.Body) : null,
                RequestId = payload.CommandId,
                IsUnread = isIncoming && !message.Read && message.At > readUpTo,
                IsDeleting = _deletingMessages.Contains(message.Id) || _deletingConversations.Contains(message.ConversationId),
            };
        }

        private static Delivery DeliveryOf(MessageStatus status) => status switch
        {
            MessageStatus.Pending => Delivery.Sending,
            MessageStatus.Delivered => Delivery.Delivered,
            MessageStatus.Failed => Delivery.Failed(),
            _ => Delivery.Sent,
        };

        private static Delivery DeliveryOf(PlainCommand plain) => plain.Command.State switch
        {
            CommandState.Queued => plain.IsLocal ? Delivery.WaitingServer : Delivery.WaitingPhone,
            CommandState.Accepted => Delivery.Sending,
            CommandState.Sent => Delivery.Sent,
            CommandState.Delivered => Delivery.Delivered,
            CommandState.Failed => Delivery.Failed(plain.Command.ErrorCode),
            CommandState.Expired => Delivery.Expired,
            _ => Delivery.Uncertain,
        };

        private static void Add(HashSet<string> set, string? id)
        {
            if (id is not null)
            {
                set.Add(id);
            }
        }
    }

    /// <summary>The inbox is rebuilt on every change, but a text never changes: its code is looked for once.</summary>
    private static class CodeCache
    {
        private static readonly ConcurrentDictionary<string, (string Body, string? Code)> Codes = new(StringComparer.Ordinal);

        public static string? Find(string id, string body)
        {
            if (!Codes.TryGetValue(id, out var known) || known.Body != body)
            {
                Codes[id] = known = (body, CodeDetector.Find(body));
            }

            return known.Code;
        }
    }
}

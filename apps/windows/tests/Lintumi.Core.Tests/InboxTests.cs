using System.Text;

namespace Lintumi.Core.Tests;

public sealed class InboxTests
{
    private const string Marina = "+551155500118";

    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeMilliseconds(1_800_000_000_000);

    private static readonly Person[] People = [new("Marina Sales", Marina), new("Tomás Rey", "+552155500177")];

    [Fact]
    public void Groups_sorts_and_counts()
    {
        var inbox = Build(
            [Text("a", at: 10, read: false), Text("b", at: 5), Text("x", "c2", at: 20, read: false, to: "40404", sim: 2)],
            readUpTo: new() { ["c2"] = 20 });
        Assert.Equal(["c2", "c1"], inbox.Conversations.Select(conversation => conversation.Id));
        Assert.Equal(["b", "a"], inbox.Conversations[1].Items.Select(item => item.Id));
        Assert.Equal("Marina Sales", inbox.Conversations[1].Title);
        Assert.Equal(1, inbox.Unread);
        Assert.True(inbox.HasTwoSims);
    }

    [Fact]
    public void The_same_records_make_equal_inboxes()
    {
        Inbox Make(string body) => Build([Text("a", at: 10, body: body)], [Sending("k", CommandState.Queued)]);
        Assert.Equal(Make("Hi"), Make("Hi"));
        Assert.Equal(Make("Hi").GetHashCode(), Make("Hi").GetHashCode());
        Assert.NotEqual(Make("Hi"), Make("Ho"));
    }

    [Fact]
    public void A_text_is_never_sent_before_the_phone_says_so()
    {
        static Delivery? Of(PlainCommand command) => Build([Text("a", at: 1)], [command]).Conversations[0].Last?.Delivery;
        Assert.Equal(Delivery.WaitingServer, Of(Sending("k", CommandState.Queued, isLocal: true)));
        Assert.Equal(Delivery.WaitingPhone, Of(Sending("k", CommandState.Queued)));
        Assert.Equal(Delivery.Sending, Of(Sending("k", CommandState.Accepted)));
        Assert.Equal(Delivery.Sent, Of(Sending("k", CommandState.Sent)));
        Assert.Equal(Delivery.Delivered, Of(Sending("k", CommandState.Delivered)));
        Assert.Equal(Delivery.Failed("no_service"), Of(Sending("k", CommandState.Failed, error: "no_service")));
        Assert.Equal(Delivery.Expired, Of(Sending("k", CommandState.Expired)));
        Assert.Equal(Delivery.Uncertain, Of(Sending("k", CommandState.Uncertain)));
        Assert.Null(Of(Sending("k", CommandState.Failed, error: "cancelled")));
    }

    [Fact]
    public void The_message_takes_the_place_of_its_command()
    {
        var byCommand = Build([Out("m", MessageStatus.Sent, command: "k")], [Sending("k", CommandState.Sent)]);
        Assert.Equal(["m"], Items(byCommand).Select(item => item.Id));
        var byMessage = Build([Out("m", MessageStatus.Sent)], [Sending("k", CommandState.Sent, message: "m")]);
        Assert.Equal(["m"], Items(byMessage).Select(item => item.Id));
        Assert.Empty(Inbox.Build([], People, [Sending("k", CommandState.Sent, message: "m")], deletedIds: ["m"]).Conversations);
    }

    [Theory]
    [InlineData(MessageStatus.Pending)]
    [InlineData(MessageStatus.Sent)]
    public void A_failure_wins_over_an_older_record(MessageStatus status)
    {
        var byCommand = Build([Out("m", status, command: "k")], [Sending("k", CommandState.Failed)]);
        Assert.Equal([Delivery.Failed()], Items(byCommand).Select(item => item.Delivery));
        var byMessage = Build([Out("m", status)], [Sending("k", CommandState.Failed, message: "m")]);
        Assert.Equal([Delivery.Failed()], Items(byMessage).Select(item => item.Delivery));
    }

    [Fact]
    public void A_command_the_server_removed_is_not_waited_for()
    {
        const long Week = 7L * 24 * 3600 * 1000;
        static PlainCommand Old(string id, CommandState state, long age, bool isLocal = false)
        {
            var plain = Sending(id, state, isLocal: isLocal);
            return plain with { Command = plain.Command with { CreatedAt = Now.ToUnixTimeMilliseconds() - age } };
        }

        static Delivery? Of(PlainCommand command, params PlainMessage[] messages) =>
            Build(messages, [command]).Conversations[0].Last?.Delivery;
        Assert.Equal(Delivery.WaitingPhone, Of(Old("k", CommandState.Queued, Week)));
        Assert.Equal(Delivery.Sending, Of(Old("k", CommandState.Accepted, Week)));
        Assert.Equal(Delivery.Expired, Of(Old("k", CommandState.Queued, Week + 1, isLocal: true)));
        Assert.Equal(Delivery.Expired, Of(Old("k", CommandState.Queued, Week + 1)));
        Assert.Equal(Delivery.Uncertain, Of(Old("k", CommandState.Accepted, Week + 1)));
        Assert.Equal(Delivery.Failed(), Of(Old("k", CommandState.Failed, Week + 1)));

        var pending = Out("m", MessageStatus.Pending, command: "k");
        Assert.Equal(Delivery.Sending, Of(Old("k", CommandState.Accepted, Week), pending));
        Assert.Equal(Delivery.Uncertain, Of(Old("k", CommandState.Queued, Week + 1), pending));
        Assert.Equal(Delivery.Uncertain, Of(Old("k", CommandState.Accepted, Week + 1), pending));

        var delete = Old("d", CommandState.Queued, Week + 1) with { Send = null, Delete = new() { MessageIds = ["a"] } };
        Assert.False(Items(Build([Text("a", at: 10)], [delete])).Single().IsDeleting);
    }

    [Fact]
    public void Null_sender_and_sim()
    {
        const string Json = """{"addresses":["BANCO"],"from":null,"body":"Your code: 123-456","sim":null}""";
        var plain = Text("a", at: 1) with { Payload = CoreJson.Decode<MessagePayload>(Encoding.UTF8.GetBytes(Json)) };
        var inbox = Inbox.Build([plain], [], []);
        var conversation = inbox.Conversations[0];
        Assert.Equal("BANCO", conversation.Title);
        Assert.False(conversation.CanReply);
        Assert.False(inbox.HasTwoSims);
        Assert.Equal("123456", conversation.LastCode);
        Assert.Null(conversation.Sim);
    }

    [Fact]
    public void A_typed_number_finds_its_conversation()
    {
        PlainMessage[] one = [Text("a", at: 1)];
        Assert.Single(Build(one, [Sending("k", CommandState.Queued, to: "11 5550-0118")]).Conversations);
        Assert.Equal(2, Build(one, [Sending("k", CommandState.Queued, to: "+552155500118")]).Conversations.Count);
        // The same local number in two cities: no guessing.
        PlainMessage[] two = [.. one, Text("b", "c2", at: 2, to: "+552155500118")];
        Assert.Equal(3, Build(two, [Sending("k", CommandState.Queued, to: "5550-0118")]).Conversations.Count);
    }

    [Fact]
    public void Two_texts_to_a_new_number_share_a_conversation()
    {
        var inbox = Build([], [Sending("k", CommandState.Queued, to: "+15550100001"), Sending("l", CommandState.Queued, to: "+15550100001")]);
        Assert.Equal(["k", "l"], Assert.Single(inbox.Conversations).Items.Select(item => item.Id));
        Assert.Equal("new:+15550100001", inbox.Conversations[0].Id);
    }

    [Fact]
    public void A_new_text_leaves_the_archive()
    {
        var archived = new Dictionary<string, long> { ["c1"] = 10 };
        Assert.True(Inbox.Build([Text("a", at: 10)], People, [], archivedAt: archived).Conversations[0].IsArchived);
        Assert.False(Inbox.Build([Text("a", at: 10), Text("b", at: 11)], People, [], archivedAt: archived).Conversations[0].IsArchived);
    }

    [Fact]
    public void Deleting_shows_until_the_phone_did_it()
    {
        static IEnumerable<bool> Deleting(CommandState state)
        {
            var delete = Sending("k", state) with { Send = null, Delete = new() { MessageIds = ["a"] } };
            return Build([Text("a", at: 10), Text("b", at: 11)], [delete]).Conversations[0].Items.Select(item => item.IsDeleting);
        }

        Assert.Equal([true, false], Deleting(CommandState.Queued));
        Assert.Equal([false, false], Deleting(CommandState.Failed));
    }

    [Fact]
    public void Search_ignores_accents_and_finds_numbers()
    {
        var inbox = Build(
        [
            Text("a", at: 10, body: "Traga o azeite"), Text("b", at: 11, body: "ok"),
            Text("c", "c2", at: 5, body: "Your code: 123-456", to: "+552155500177"),
        ]);
        IEnumerable<string> Ids(InboxFilter filter, string query = "") => inbox.Hits(filter, query: query).Select(hit => hit.Id);
        Assert.Equal(["c2"], Ids(InboxFilter.All, "tomas"));
        Assert.Equal("a", inbox.Hits(InboxFilter.All, query: "AZEITE")[0].Item?.Id);
        Assert.Equal(["c1"], Ids(InboxFilter.All, "5550-0118"));
        Assert.Equal(["c2"], Ids(InboxFilter.Codes));
        Assert.Equal(["c1"], Ids(InboxFilter.People));
        Assert.Empty(Ids(InboxFilter.All, "nothing"));
        Assert.Equal(["Tomás Rey"], inbox.PeopleMatching("TOMÁS").Select(person => person.Name));
        Assert.Equal(["Marina Sales"], inbox.PeopleMatching("0118").Select(person => person.Name));
        Assert.Equal(["Marina Sales", "Tomás Rey"], inbox.PeopleMatching(" ").Select(person => person.Name));
    }

    [Fact]
    public void Addresses_are_read_as_on_the_phone()
    {
        Assert.Equal("+55 11 5550-0118", Addresses.Format(Marina));
        Assert.Equal("+55 11 90000-0000", Addresses.Format("+5511900000000"));
        Assert.Equal("+1 555 010-0001", Addresses.Format("+15550100001"));
        Assert.Equal("40404", Addresses.Format("40404"));
        Assert.Equal("", Addresses.Format(""));
        Assert.True(Addresses.CanReply("40404"));
        Assert.False(Addresses.CanReply("BANCO"));
        Assert.False(Addresses.IsPhone("40404"));
        Assert.Equal("MS", Addresses.Initials("Marina Sales"));
        Assert.Equal("DA", Addresses.Initials("Dad"));
        Assert.Equal("ÉL", Addresses.Initials("Élodie"));
        Assert.Null(Addresses.Initials("+55 11"));
    }

    [Fact]
    public void A_wild_time_does_not_throw() =>
        Assert.Equal(2, Build([Text("a", at: long.MaxValue), Text("b", "c2", at: long.MinValue)]).Conversations.Count);

    private static IEnumerable<ChatItem> Items(Inbox inbox) => inbox.Conversations.SelectMany(conversation => conversation.Items);

    private static Inbox Build(PlainMessage[] messages, PlainCommand[]? commands = null, Dictionary<string, long>? readUpTo = null) =>
        Inbox.Build(messages, People, commands ?? [], readUpTo, now: Now);

    private static PlainMessage Out(string id, MessageStatus status, string? command = null)
    {
        var plain = Text(id, at: 60, body: "On my way");
        return new(
            plain.Message with { Direction = Direction.Outgoing, Status = status }, plain.Payload with { CommandId = command });
    }

    private static PlainMessage Text(
        string id, string conversation = "c1", long at = 0, bool read = true, string body = "Hi", string to = Marina, int? sim = 1) => new(
        new Message
        {
            Id = id,
            ConversationId = conversation,
            Direction = Direction.Incoming,
            At = at,
            Read = read,
            Status = MessageStatus.Received,
            Payload = "",
            Seq = at,
        },
        new MessagePayload { Addresses = [to], Body = body, Sim = sim });

    private static PlainCommand Sending(
        string id, CommandState state, string to = Marina, string? error = null, string? message = null, bool isLocal = false) => new(
        new Command
        {
            Id = id,
            Type = CommandType.Send,
            Payload = "",
            State = state,
            ErrorCode = error,
            MessageId = message,
            CreatedAt = Now.ToUnixTimeMilliseconds(),
            ExpiresAt = 0,
            DeviceId = "d",
            Seq = 1,
        },
        isLocal,
        new SendPayload([to], "On my way"));
}

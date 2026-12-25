using System.Text;

namespace Lintumi.Core.Tests;

public sealed class PhoneLineTests
{
    private static readonly PhoneLine Claro = new("a", 1, null, "Claro", "+5511555501234", SimColor.Blue);
    private static readonly PhoneLine Work = new("b", 2, "Work", "Vivo", "+5511555505678", SimColor.Violet);

    [Theory]
    [InlineData(1, "Work", "Claro", "+5511555501234", "Work · 1234")]
    [InlineData(1, null, "Claro", "+5511555501234", "Claro · 1234")]
    [InlineData(1, " ", "Claro", "", "Claro")]
    [InlineData(2, null, null, null, "SIM 2")]
    [InlineData(2, null, null, "123", "SIM 2 · 123")]
    [InlineData(null, null, null, null, "SIM")]
    [InlineData(null, null, "Claro", "+5511555501234", "Claro · 1234")]
    public void Names(int? slot, string? label, string? carrier, string? number, string expected)
    {
        var line = new PhoneLine("x", slot, label, carrier, number, SimColor.Gray);
        Assert.Equal(expected, line.Name([line]));
    }

    [Fact]
    public void Two_in_the_phone_that_read_the_same_also_say_their_place()
    {
        PhoneLine first = new("a", 1, null, "Claro", null, SimColor.Blue), second = first with { Id = "b", Slot = 2 };
        var gone = first with { Id = "c", Slot = null };
        PhoneLine[] all = [first, second, gone];
        Assert.Equal(["Claro · SIM 1", "Claro · SIM 2", "Claro"], all.Select(line => line.Name(all)));
        Assert.Equal("Claro", first.Name([first, gone]));
    }

    [Fact]
    public void A_text_says_its_line_only_when_there_are_two()
    {
        var item = Build([Claro, Work], "b", 2).Conversations[0].Last!;
        Assert.Equal(new LineMark("Work · 5678", SimColor.Violet), Build([Claro, Work], "b", 2).MarkOf(item));
        Assert.Null(Build([Work], "b", 2).MarkOf(item));
        Assert.Null(Build([], null, 2).MarkOf(item));
        // Its record is not here: the place it was in.
        Assert.Equal(new LineMark("SIM 2", SimColor.Gray), Build([Claro, Work], "x", 2).MarkOf(Build([Claro, Work], "x", 2).Conversations[0].Last!));
        // One that left the phone still says where the text came to.
        Assert.Equal("Work · 5678", Build([Claro, Work with { Slot = null }], "b", 2).MarkOf(item)?.Name);
    }

    [Fact]
    public void Another_line_is_offered_only_from_the_phone()
    {
        var inbox = Build([Claro, Work], "a", 1);
        Assert.Equal([Work], inbox.OtherLines(inbox.Conversations[0].Last!));
        inbox = Build([Claro, Work with { Slot = null }], "a", 1);
        Assert.Empty(inbox.OtherLines(inbox.Conversations[0].Last!));
        Assert.Equal([Claro], inbox.LinesInPhone);
    }

    [Fact]
    public void Travels_as_in_the_contract()
    {
        Assert.Equal(SimColor.Pink, Decode("""{"slot":1,"label":null,"carrier":"Claro","number":null,"color":"pink"}""").Color);
        Assert.Equal(SimColor.Gray, Decode("""{"slot":null,"label":null,"carrier":null,"number":null,"color":"teal"}""").Color);
        Assert.DoesNotContain("simId", Encoding.UTF8.GetString(CoreJson.Encode(new SendPayload(["1"], "Hi", 1))), StringComparison.Ordinal);
        Assert.Contains("\"simId\":\"a\"", Encoding.UTF8.GetString(CoreJson.Encode(new SendPayload(["1"], "Hi", 1, "a"))), StringComparison.Ordinal);
    }

    private static SimPayload Decode(string json) => CoreJson.Decode<SimPayload>(Encoding.UTF8.GetBytes(json));

    private static Inbox Build(PhoneLine[] lines, string? simId, int? sim) => Inbox.Build(
        [
            new(
                new Message
                {
                    Id = "m", ConversationId = "c", Direction = Direction.Incoming, At = 1, Read = true, Status = MessageStatus.Received,
                    Payload = "", Seq = 1,
                },
                new MessagePayload { Addresses = ["40404"], From = "40404", Body = "Hi", Sim = sim, SimId = simId }),
        ],
        [],
        [],
        lines: lines);
}

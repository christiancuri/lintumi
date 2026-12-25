using System.Threading.Channels;
using Lintumi.Core;

namespace Lintumi.Desktop.Demo;

/// <summary>Pretends to be the engine and the phone. Nothing here is real, and the network is not touched.</summary>
public sealed class DemoSession(bool isPortuguese, bool isOnline, bool fails, TimeProvider time) : ISession
{
    private readonly Channel<SyncEvent> _events = Channel.CreateUnbounded<SyncEvent>();
    private readonly List<PlainMessage> _messages = [];
    private readonly List<PlainCommand> _commands = [];
    private readonly Dictionary<string, long> _readUpTo = [];
    private readonly Dictionary<string, long> _archivedAt = [];
    private List<Person> _people = [];
    private List<PhoneLine> _lines = [];

    public IAsyncEnumerable<SyncEvent> Events => _events.Reader.ReadAllAsync();

    private long Now => time.GetUtcNow().ToUnixTimeMilliseconds();

    public Task RunAsync(CancellationToken cancellation)
    {
        Fill();
        Emit(new SyncEvent.Connected(true));
        Emit(new SyncEvent.PhoneChanged(new PhoneStatus(isOnline, Now - 4_800_000)));
        Emit(new SyncEvent.Synced(time.GetUtcNow()));
        Publish();
        return Task.CompletedTask;
    }

    public void Reconnect()
    {
    }

    public Task UnlinkAsync() => Task.CompletedTask;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public void RefuseKey() => Emit(new SyncEvent.KeyRefused(true));

    /// <summary>A text comes in now.</summary>
    public void Receive(string conversation, string english, string portuguese)
    {
        var last = _messages.Last(plain => plain.Message.ConversationId == conversation && plain.Message.Direction == Direction.Incoming);
        var id = Guid.NewGuid().ToString();
        _messages.Add(new PlainMessage(
            last.Message with { Id = id, At = Math.Max(Now, _messages.Max(plain => plain.Message.At) + 1000), Read = false, Seq = _messages.Count },
            last.Payload with { Body = Say(english, portuguese) }));
        _readUpTo.Remove(conversation);
        var inbox = Publish();
        var found = inbox.Conversation(conversation)!;
        Emit(new SyncEvent.Arrived(found.Items.First(item => item.Id == id), found.Title));
    }

    public void Miss() => Emit(new SyncEvent.Missed(_messages.Where(plain => !plain.Message.Read).Select(plain => plain.Message.Id).ToValueList()));

    public Task<string> SendAsync(IReadOnlyList<string> addresses, string body, int? sim, string? simId)
    {
        var id = Guid.NewGuid().ToString();
        // The invented day may be later than the clock.
        var now = Math.Max(Now, _messages.Max(plain => plain.Message.At) + 60_000);
        _commands.Add(new PlainCommand(
            new Command
            {
                Id = id,
                Type = CommandType.Send,
                Payload = "",
                State = CommandState.Queued,
                CreatedAt = now,
                ExpiresAt = 0,
                DeviceId = "",
                Seq = 0,
            },
            Send: new SendPayload(addresses.ToValueList(), body, sim, simId)));
        Publish();
        if (isOnline)
        {
            _ = DeliverAsync(id);
        }

        return Task.FromResult(id);
    }

    public Task CancelAsync(string commandId) => DismissAsync(commandId);

    public Task DismissAsync(string commandId) => Change(() => _commands.RemoveAll(plain => plain.Command.Id == commandId));

    public Task MarkReadAsync(string conversationId) => Change(() => _readUpTo[conversationId] = long.MaxValue);

    public Task DeleteConversationAsync(string conversationId) =>
        Change(() => _messages.RemoveAll(plain => plain.Message.ConversationId == conversationId));

    public Task DeleteMessageAsync(string messageId) => Change(() => _messages.RemoveAll(plain => plain.Message.Id == messageId));

    public Task SetArchivedAsync(bool archived, string conversationId) =>
        Change(() => _archivedAt[conversationId] = archived ? long.MaxValue : 0);

    public Task<byte[]> AttachmentAsync(string attachmentId) => Task.FromException<byte[]>(new FileNotFoundException());

    private void Emit(SyncEvent change) => _events.Writer.TryWrite(change);

    private Inbox Publish()
    {
        var inbox = Inbox.Build(
            _messages, _people, _commands, readUpTo: _readUpTo, archivedAt: _archivedAt, now: time.GetUtcNow(), lines: _lines);
        Emit(new SyncEvent.InboxChanged(inbox));
        return inbox;
    }

    private Task Change(Action change)
    {
        change();
        Publish();
        return Task.CompletedTask;
    }

    private async Task DeliverAsync(string id)
    {
        CommandState[] states = fails ? [CommandState.Failed] : [CommandState.Accepted, CommandState.Sent, CommandState.Delivered];
        foreach (var state in states)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(fails ? 100 : 700), time);
            var index = _commands.FindIndex(plain => plain.Command.Id == id);
            if (index < 0)
            {
                return;
            }

            _commands[index] = _commands[index] with { Command = _commands[index].Command with { State = state } };
            Publish();
        }
    }

    // Invented data, the same as on the Mac.

    private string Say(string english, string portuguese) => isPortuguese ? portuguese : english;

    private static (Direction Direction, string Body) In(string body) => (Direction.Incoming, body);

    private static (Direction Direction, string Body) Out(string body) => (Direction.Outgoing, body);

    private void Add(
        string id, string address, int hour, int minute, (Direction Direction, string Body)[] texts, int daysAgo = 0, int unread = 0, int sim = 1)
    {
        var today = time.GetLocalNow();
        var last = new DateTimeOffset(today.Date.AddDays(-daysAgo).AddHours(hour).AddMinutes(minute), today.Offset);
        for (var index = 0; index < texts.Length; index++)
        {
            var (direction, body) = texts[index];
            var isIncoming = direction == Direction.Incoming;
            _messages.Add(new PlainMessage(
                new Message
                {
                    Id = $"{id}-{index}",
                    ConversationId = id,
                    Direction = direction,
                    At = last.AddMinutes(index - texts.Length + 1).ToUnixTimeMilliseconds(),
                    Read = index < texts.Length - unread,
                    Status = isIncoming ? MessageStatus.Received : MessageStatus.Delivered,
                    Payload = "",
                    Seq = index,
                },
                new MessagePayload { Addresses = [address], From = isIncoming ? address : null, Body = body, Sim = sim, SimId = LineId(sim) }));
        }
    }

    internal static string LineId(int slot) => FormattableString.Invariant($"line-{slot}");

    private void Fill()
    {
        _lines =
        [
            new(LineId(1), 1, null, "Claro", "+551155551234", SimColor.Blue),
            new(LineId(2), 2, Say("Work", "Trabalho"), "Vivo", "+551155550162", SimColor.Violet),
        ];
        _people =
        [
            new("Marina Sales", "+551155500118"), new(Say("Dad", "Pai"), "+551155500103"), new("Tomás Rey", "+552155500177"),
            new("Banco Aurora", "5550"), new("Pixwave", "5557"), new("Correio Express", "5552"), new("Clínica Horizonte", "5559"),
        ];
        Add("ms", "+551155500118", 14, 32,
        [
            In(Say("Dinner tonight? Just us, nothing fancy", "Jantar hoje? Só a gente, nada chique")),
            Out(Say("Yes! Your place or mine?", "Bora! Na sua casa ou na minha?")),
            In(Say("Mine. I found the recipe your mother used to make", "Na minha. Achei a receita que a sua mãe fazia")),
            In(Say("Can you bring the good olive oil?", "Traz aquele azeite bom?")),
            Out(Say("Already in the bag", "Já está na sacola")),
            Out(Say("Is 7 ok? I leave work at 6", "Pode ser às 7? Saio do trabalho às 6")),
            In(Say("Perfect, see you at 7 then", "Perfeito, até as 7 então")),
        ], unread: 2);
        Add("ba", "5550", 14, 28,
        [
            In(Say("Banco Aurora: purchase of R$ 64,90 approved at Padaria Central.", "Banco Aurora: compra de R$ 64,90 aprovada na Padaria Central.")),
            In(Say(
                "Banco Aurora: 482 913 is your access code. We never call to ask for it.",
                "Banco Aurora: 482 913 é seu código de acesso. Nunca ligamos para pedir.")),
        ], unread: 1);
        Add("da", "+551155500103", 13, 10,
        [
            Out(Say("Which weekend works for you?", "Qual fim de semana é melhor para você?")),
            In(Say("The 16th. Did you book the tickets?", "O dia 16. Já comprou as passagens?")),
        ], sim: 2);
        Add("px", "5557", 11, 46,
            [In(Say("Use 7305 to sign in to Pixwave. Your login code.", "Use o código 7305 para entrar na Pixwave."))], sim: 2);
        Add("tr", "+552155500177", 10, 2,
        [
            In(Say("Can you send me the floor plan?", "Me manda a planta do apartamento?")),
            Out(Say("I will send it tonight", "Mando hoje à noite")),
        ]);
        Add("ce", "5552", 9, 15, [In(Say("Your parcel arrives today, 2 to 6 pm", "Sua encomenda chega hoje, das 14h às 18h"))]);
        Add("un", "+551155500142", 16, 40, [In(Say("Hi, is the bike still available?", "Oi, a bicicleta ainda está à venda?"))], daysAgo: 2);
        Add("ch", "5559", 11, 5,
            [In(Say("Appointment Monday at 9:30. Reply YES to confirm", "Consulta segunda às 9:30. Responda SIM para confirmar"))], daysAgo: 2);
    }
}

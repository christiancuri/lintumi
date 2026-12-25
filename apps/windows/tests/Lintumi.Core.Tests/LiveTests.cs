using Lintumi.TestServer;

namespace Lintumi.Core.Tests;

/// <summary>
/// The whole way with a pretend phone and made-up data: always against the stand-in, and against a real API with
/// <c>LINTUMI_TEST_API=http://localhost:3100 dotnet test --filter LiveTests</c>, only on this machine. Passing on both is what
/// keeps the stand-in honest.
/// </summary>
public sealed class LiveTests
{
    private const string Marina = "+15550100001";
    private const string Bank = "40404";

    /// <summary>
    /// Links the running app, sends it a code, then deletes the account. The text of the app's QR code comes in
    /// <c>LINTUMI_TEST_LINK</c>.
    /// </summary>
    [LiveFact("LINTUMI_TEST_LINK", Timeout = 60_000)]
    public async Task Link_the_running_app()
    {
        var link = Parse(Environment.GetEnvironmentVariable("LINTUMI_TEST_LINK")!);
        using var transport = new HttpTransport();
        using var phone = await PretendPhone.RegisterAsync(LiveFactAttribute.Server!, transport);
        await phone.PutAsync("old", Payload(Bank, "Your code: 111-222"), age: TimeSpan.FromHours(1));
        await phone.ApproveAsync(link);
        await Task.Delay(TimeSpan.FromSeconds(8));
        await phone.PutAsync("new", Payload(Bank, "Your code: 333-444"));
        await Task.Delay(TimeSpan.FromSeconds(8));
        await phone.DeleteAccountAsync();
    }

    [Fact(Timeout = 60_000)]
    public Task Stand_in_link_read_send_rotate_and_unlink() => OnStandInAsync(LinkReadSendRotateAndUnlinkAsync);

    [LiveFact(Timeout = 60_000)]
    public Task Link_read_send_rotate_and_unlink() => LinkReadSendRotateAndUnlinkAsync(LiveFactAttribute.Server!);

    [Fact(Timeout = 60_000)]
    public Task Stand_in_phone_that_works_by_itself() => OnStandInAsync(PhoneThatWorksByItselfAsync);

    [LiveFact(Timeout = 60_000)]
    public Task Phone_that_works_by_itself() => PhoneThatWorksByItselfAsync(LiveFactAttribute.Server!);

    [Fact(Timeout = 60_000)]
    public Task Stand_in_answers_with_the_codes_of_the_contract() => OnStandInAsync(CodesOfTheContractAsync);

    [LiveFact(Timeout = 60_000)]
    public Task Answers_with_the_codes_of_the_contract() => CodesOfTheContractAsync(LiveFactAttribute.Server!);

    private static async Task OnStandInAsync(Func<Uri, Task> scenario)
    {
        await using var host = await Host.StartAsync();
        await scenario(host.Address);
    }

    private static async Task LinkReadSendRotateAndUnlinkAsync(Uri server)
    {
        using var transport = new HttpTransport();
        using var phone = await PretendPhone.RegisterAsync(server, transport);
        await phone.PutAsync("old", Payload(Marina, "Your code: 111-222"));

        var accounts = new AccountStore(new MemorySecretStore());
        var linker = new Linker(server, transport, accounts);
        var offer = await linker.OfferAsync("Test PC");
        Assert.Null(await linker.ClaimAsync(offer));
        await phone.ApproveAsync(offer.Link);
        var account = await linker.ClaimAsync(offer);
        Assert.NotNull(account);
        await using var engine = new SyncEngine(account, new ApiClient(server, transport, accounts, account), directory: null);
        var run = engine.RunAsync();
        await using var events = engine.Events.GetAsyncEnumerator();

        // History comes without a pop-up, then a new code has one.
        await ItemAsync(events, item => item.Id == "old");
        await NextAsync<SyncEvent.Synced>(events);
        await phone.PutAsync("new", Payload(Marina, "Your code: 333-444", sim: 2));
        var arrived = (await NextAsync<SyncEvent.Arrived>(events)).Item;
        Assert.Equal(("333444", 2), (arrived.Code, arrived.Sim));

        // A text goes through the phone.
        var id = await engine.SendAsync([Marina], "On my way", 1);
        await ItemAsync(events, item => item.Id == id && item.Delivery == Delivery.WaitingPhone);
        var command = Assert.Single(await phone.PendingAsync());
        Assert.Equal(id, command.Id);
        var plain = new KeyRing(phone.Bundle).Open(command.Payload, EnvelopeKind.Command(CommandType.Send, command.ExpiresAt), id);
        Assert.Equal(new SendPayload([Marina], "On my way", 1), CoreJson.Decode<SendPayload>(plain));
        await phone.MoveAsync(command, CommandState.Accepted);
        await ItemAsync(events, item => item.Id == id && item.Delivery == Delivery.Sending);
        await phone.PutAsync(
            "out", Payload(Marina, "On my way") with { From = null, CommandId = id }, Direction.Outgoing, MessageStatus.Sent);
        await phone.MoveAsync(command, CommandState.Sent, "out");
        await ItemAsync(events, item => item.Id == "out" && item.Delivery == Delivery.Sent);
        Assert.Equal(3, Items(engine.Inbox).Count());

        // Taking a text back before the phone has it.
        var regret = await engine.SendAsync([Marina], "Never mind", null);
        await ItemAsync(events, item => item.Id == regret && item.Delivery == Delivery.WaitingPhone);
        await engine.CancelAsync(regret);
        Assert.DoesNotContain(Items(engine.Inbox), item => item.Id == regret);

        // Reading and deleting are commands too.
        await engine.MarkReadAsync("conversation");
        Assert.Equal(0, engine.Inbox.Unread);
        await engine.DeleteMessageAsync("old");
        var deletion = await phone.PendingAsync(CommandType.Delete);
        await phone.DeleteAsync("old");
        await phone.MoveAsync(deletion, CommandState.Sent);
        while (Items(engine.Inbox).Any(item => item.Id == "old"))
        {
            await NextAsync<SyncEvent.InboxChanged>(events);
        }

        // The key changes, and the PC follows.
        await phone.RotateAsync();
        await phone.PutAsync("second-epoch", Payload(Marina, "Still here?"));
        await ItemAsync(events, item => item.Id == "second-epoch");
        Assert.Equal(phone.Bundle, accounts.Load()?.Bundle);

        // Unlinking from the phone leaves nothing here.
        await phone.UnlinkAsync(account.DeviceId);
        await NextAsync<SyncEvent.Ended>(events);
        await run;
        Assert.Null(accounts.Load());
        await phone.DeleteAccountAsync();
    }

    private static async Task PhoneThatWorksByItselfAsync(Uri server)
    {
        using var transport = new HttpTransport();
        using var phone = await PretendPhone.RegisterAsync(server, transport);
        await phone.PutLinesAsync(SampleData.Lines);
        await phone.AddAsync(SampleData.Conversations(portuguese: false));
        var (accounts, account) = await LinkAsync(server, transport, phone);
        await using var engine = new SyncEngine(account, new ApiClient(server, transport, accounts, account), directory: null);
        var run = engine.RunAsync();
        await using var events = engine.Events.GetAsyncEnumerator();

        Assert.False((await NextAsync<SyncEvent.PhoneChanged>(events)).Phone.Online);
        await NextAsync<SyncEvent.Synced>(events);
        Assert.Equal(7, engine.Inbox.Conversations.Count);
        Assert.Equal(2, engine.Inbox.Unread);
        var marina = engine.Inbox.Conversations.Single(conversation => conversation.Title == "Marina Sales");

        Assert.Equal(["Claro · 1234", "Work · 0162"], engine.Inbox.LinesInPhone.Select(engine.Inbox.NameOf));
        Assert.Equal("Claro · 1234", engine.Inbox.MarkOf(marina.Last!)?.Name);

        phone.GoOnline();
        Assert.True((await NextAsync<SyncEvent.PhoneChanged>(events)).Phone.Online);

        // The second SIM is taken out, and this PC did not hear of it yet.
        var work = engine.Inbox.LinesInPhone.Last();
        await phone.PutLinesAsync(SampleData.Lines[0], SampleData.Lines[1] with { Slot = null });
        var late = await engine.SendAsync([SampleData.Marina], "On my way", work.Slot, work.Id);
        await ItemAsync(events, item => item.Id == late && item.Delivery == Delivery.Failed("sim_missing"));
        Assert.Equal((late, work.Id), (phone.Done[^1].Id, phone.Done[^1].SimId));
        await engine.DismissAsync(late);
        Assert.Single(engine.Inbox.LinesInPhone);
        await phone.PutLinesAsync(SampleData.Lines);

        var photo = SampleData.Photo();
        await phone.ReceiveAsync(SampleData.Marina, "Look at this", 2, photo);
        var arrived = (await NextAsync<SyncEvent.Arrived>(events)).Item;
        Assert.Equal((marina.Id, 2), (arrived.ConversationId, arrived.Sim));
        Assert.Equal(photo.Bytes, await engine.AttachmentAsync(Assert.Single(arrived.Attachments).Id));

        await engine.SendAsync([SampleData.Marina], "On my way", 2);
        await ItemAsync(events, item => item.Body == "On my way" && item.Delivery == Delivery.Delivered);
        await engine.SendAsync([PretendPhone.FailingNumber], "Nobody home", null);
        await ItemAsync(events, item => item.Body == "Nobody home" && item.Delivery?.State == DeliveryState.Failed);
        await engine.MarkReadAsync(marina.Id);
        await engine.DeleteConversationAsync(marina.Id);
        while (phone.Done.Count < 4)
        {
            await Task.Delay(20);
        }

        Assert.Equal([CommandType.Send, CommandType.Send, CommandType.Send, CommandType.MarkRead, CommandType.Delete], phone.Done.Select(done => done.Type));
        Assert.Equal((SampleData.Marina, "On my way", 2), (phone.Done[0].Addresses![0], phone.Done[0].Body, phone.Done[0].Sim));
        Assert.Equal(marina.Id, phone.Done[3].ConversationId);

        await phone.GoOfflineAsync();
        Assert.False((await NextAsync<SyncEvent.PhoneChanged>(events)).Phone.Online);

        // A key that does not follow from the phone's is refused, and the next good one is taken.
        await phone.ForgeAsync();
        Assert.True((await NextAsync<SyncEvent.KeyRefused>(events)).IsRefused);
        await phone.RotateAsync();
        await phone.ReceiveAsync(SampleData.Bank, "Still here");
        Assert.False((await NextAsync<SyncEvent.KeyRefused>(events)).IsRefused);
        await ItemAsync(events, item => item.Body == "Still here");

        await engine.UnlinkAsync();
        await run;
        Assert.Null(accounts.Load());
        await phone.DeleteAccountAsync();
    }

    private static async Task CodesOfTheContractAsync(Uri server)
    {
        using var transport = new HttpTransport();
        using var phone = await PretendPhone.RegisterAsync(server, transport);
        var (accounts, account) = await LinkAsync(server, transport, phone);
        var pc = new ApiClient(server, transport, accounts, account);
        var stranger = new ApiClient(server, transport, new MemoryAccounts(), null);

        Task Refresh(string token) => stranger.SendAsync("POST", "auth/refresh", new { refreshToken = token }, auth: false);
        await RefusedAsync(401, "invalid_refresh_token", Refresh(new string('a', 43)));
        await Refresh(account.RefreshToken);
        await RefusedAsync(409, "refresh_conflict", Refresh(account.RefreshToken));

        await RefusedAsync(404, "pairing_not_found", stranger.SendAsync("POST", "pairings/AAAAAAAAAAAAAAAAAAAAAA/claim", new { pollToken = new string('a', 43) }, auth: false));
        await RefusedAsync(403, "forbidden", pc.SendAsync("GET", "commands/pending"));
        await RefusedAsync(404, "no_key", pc.SendAsync("GET", "keys/me"));
        await RefusedAsync(404, "attachment_not_found", pc.SendAsync("GET", "attachments/none"));
        await RefusedAsync(404, "not_found", pc.SendAsync("GET", "nothing"));

        // Records: the same one again is not a change.
        await phone.PutAsync("one", Payload(Marina, "Hello"));
        var first = await pc.CallAsync<Changes>("GET", "sync/changes?since=0&limit=1");
        await phone.CallAsync("PUT", "sync/messages", new { messages = first.Messages.Select(change => change.Record), deleted = new[] { "unknown" } });
        Assert.Equal(first.Seq, (await pc.CallAsync<Changes>("GET", "sync/changes?since=0")).Seq);
        await phone.DeleteAsync("one");
        var gone = await pc.CallAsync<Changes>("GET", $"sync/changes?since={first.Seq}");
        Assert.Equal((first.Seq + 1, false), (gone.Seq, gone.HasMore));
        Assert.Null(Assert.Single(gone.Messages).Record);
        await RefusedAsync(400, "invalid_request", pc.SendAsync("GET", "sync/changes?since=-1"));

        // Commands
        var expiresAt = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeMilliseconds();
        var id = Guid.NewGuid().ToString();
        var payload = new KeyRing(account.Bundle).Seal("{}"u8.ToArray(), EnvelopeKind.Command(CommandType.MarkRead, expiresAt), id);
        Task<Command> Post(string payload, long expiresAt) => pc.CallAsync<Command>("POST", "commands", new { id, type = "mark_read", payload, expiresAt });
        await RefusedAsync(400, "invalid_expiry", Post(payload, expiresAt - (2 * 60 * 60 * 1000)));
        var made = await Post(payload, expiresAt);
        Assert.Equal((CommandState.Queued, account.DeviceId), (made.State, made.DeviceId));
        Assert.Equal(made, await Post(payload, expiresAt));
        await RefusedAsync(409, "command_conflict", Post(payload, expiresAt + 1));
        await RefusedAsync(404, "command_not_found", pc.SendAsync("POST", $"commands/{Guid.NewGuid()}/cancel"));
        await phone.MoveAsync(made, CommandState.Accepted);
        await RefusedAsync(409, "invalid_transition", pc.SendAsync("POST", $"commands/{id}/cancel"));
        await RefusedAsync(409, "invalid_transition", phone.MoveAsync(made, CommandState.Delivered));
        await phone.MoveAsync(made, CommandState.Sent);
        await phone.MoveAsync(made, CommandState.Sent);
        await RefusedAsync(409, "invalid_transition", phone.MoveAsync(made, CommandState.Failed));
        Assert.Empty(await phone.PendingAsync());

        // Keys
        using var key = account.OpenDeviceKey();
        var wrapped = Wrap.Seal("{}"u8.ToArray(), Base64Url.Encode(key.PublicKey), WrapContext.Rotate(account.DeviceId, 2));
        object Entry(string deviceId) => new { deviceId, wrapped.PublicKey, wrapped.Wrapped };
        Task Rotate(int epoch, params object[] entries) => phone.CallAsync("POST", "keys/rotate", new { epoch, entries });
        await RefusedAsync(409, "entries_mismatch", Rotate(2));
        await RefusedAsync(404, "device_not_found", Rotate(2, Entry(Guid.NewGuid().ToString())));
        await RefusedAsync(409, "epoch_conflict", Rotate(3, Entry(account.DeviceId)));
        await Rotate(2, Entry(account.DeviceId));
        await Rotate(2, Entry(account.DeviceId));
        Assert.Equal(new DeviceKey(2, wrapped.PublicKey, wrapped.Wrapped), await pc.CallAsync<DeviceKey>("GET", "keys/me"));

        await RefusedAsync(404, "device_not_found", phone.UnlinkAsync(Guid.NewGuid().ToString()));
        await phone.UnlinkAsync(account.DeviceId);
        var ended = await Assert.ThrowsAsync<ApiException>(() => pc.SendAsync("GET", "me"));
        Assert.Equal(ApiError.SessionEnded, ended.Error);
        await phone.DeleteAccountAsync();
    }

    private static async Task RefusedAsync(int status, string code, Task call)
    {
        var error = await Assert.ThrowsAsync<ApiException>(() => call);
        Assert.Equal((status, code), (error.Status, error.Code));
    }

    private static async Task<(AccountStore Accounts, Account Account)> LinkAsync(Uri server, ITransport transport, PretendPhone phone)
    {
        var accounts = new AccountStore(new MemorySecretStore());
        var linker = new Linker(server, transport, accounts);
        var offer = await linker.OfferAsync("Test PC");
        await phone.ApproveAsync(offer.Link);
        return (accounts, (await linker.ClaimAsync(offer))!);
    }

    private static MessagePayload Payload(string from, string body, int sim = 1) => new() { Addresses = [from], From = from, Body = body, Sim = sim };

    private static IEnumerable<ChatItem> Items(Inbox inbox) => inbox.Conversations.SelectMany(conversation => conversation.Items);

    /// <summary>Reads events until one is of this type.</summary>
    private static async Task<T> NextAsync<T>(IAsyncEnumerator<SyncEvent> events)
        where T : SyncEvent
    {
        while (await events.MoveNextAsync())
        {
            if (events.Current is T found)
            {
                return found;
            }
        }

        throw new InvalidOperationException("no more events");
    }

    private static async Task ItemAsync(IAsyncEnumerator<SyncEvent> events, Func<ChatItem, bool> fits)
    {
        while (!Items((await NextAsync<SyncEvent.InboxChanged>(events)).Inbox).Any(fits))
        {
            // Keep reading.
        }
    }

    private static PairingLink Parse(string text)
    {
        var values = new Uri(text).Query.TrimStart('?').Split('&').Select(pair => pair.Split('=', 2)).ToDictionary(pair => pair[0], pair => pair[1]);
        return new(values["id"], values["k"], Base64Url.Decode(values["s"]));
    }
}

[AttributeUsage(AttributeTargets.Method)]
internal sealed class LiveFactAttribute : FactAttribute
{
    /// <param name="alsoNeeds">Another variable that must be there.</param>
    public LiveFactAttribute(string? alsoNeeds = null)
    {
        if (Server is null || (alsoNeeds is not null && Environment.GetEnvironmentVariable(alsoNeeds) is null))
        {
            Skip = "Needs LINTUMI_TEST_API" + (alsoNeeds is null ? "" : " and " + alsoNeeds) + ".";
        }
    }

    public static Uri? Server { get; } =
        Uri.TryCreate(Environment.GetEnvironmentVariable("LINTUMI_TEST_API"), UriKind.Absolute, out var server) && server.IsLoopback ? server : null;
}

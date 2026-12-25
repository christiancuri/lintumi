using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Lintumi.Core.Tests;

public sealed class SyncEngineTests : IDisposable
{
    private readonly FakeServer _server = new();
    private readonly Account _account = Samples.Account();
    private readonly MemoryAccounts _accounts;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "lintumi-tests-" + Guid.NewGuid().ToString("N"));

    public SyncEngineTests() => _accounts = new(_account);

    public enum Forgery
    {
        OtherKeys,
        MissingOldKey,
        OtherConvKey,
        NotABundle,
        ForAnotherDevice,
    }

    [Fact(Timeout = 60_000)]
    public async Task History_is_silent_and_new_texts_arrive_once()
    {
        var first = Page(1, more: true, Text("a", "Your code: 111-222", 1));
        var second = Page(2, more: false, Text("b", "Your code: 333-444", 2));
        var third = Page(4, more: false, Text("c", "Your code: 555-666", 3), Text("a", "Your code: 111-222", 4));
        _server.On("GET sync/changes", request => (200, request.Url.Query switch
        {
            "?since=0&limit=500" => first,
            "?since=1&limit=500" => second,
            _ => third,
        }));
        await using var engine = Engine();
        using var stop = new CancellationTokenSource();
        var run = engine.RunAsync(stop.Token);
        PhoneStatus? phone = null;
        var synced = 0;
        await foreach (var found in engine.Events)
        {
            if (found is SyncEvent.Arrived arrived)
            {
                Assert.Equal("555666", arrived.Item.Code);
                Assert.Equal("40404", arrived.Sender);
                break;
            }

            phone = found is SyncEvent.PhoneChanged change ? change.Phone : phone;
            if (found is SyncEvent.Synced && ++synced == 1)
            {
                _server.Change(4);
            }
        }

        Assert.False(phone?.Online);
        Assert.Equal(3, engine.Inbox.Conversations[0].Items.Count);
        await stop.CancelAsync();
        await run;
        await foreach (var found in engine.Events)
        {
            Assert.IsNotType<SyncEvent.Arrived>(found);
            Assert.IsNotType<SyncEvent.Ended>(found);
        }

        Assert.NotNull(_accounts.Load());
    }

    [Fact(Timeout = 60_000)]
    public async Task An_update_from_0_3_0_reads_again_and_brings_the_SIMs_without_a_sound()
    {
        // It was read past the SIMs, and has a text that nobody saw yet.
        _server.On("GET sync/changes", 200, Page(5, more: false, Text("a", "Hi", 1)));
        string sent;
        await using (var old = Engine(_directory))
        {
            await old.PullAsync();
            old.IsFlushing = true;
            sent = await old.SendAsync(["40404"], "Yes", null);
        }

        using (var db = new Database(Path.Combine(_directory, "records.sqlite")))
        {
            db.Execute("DROP TABLE sims; DELETE FROM meta WHERE key = 'history_end';");
        }

        var id = "sim-1";
        var sim = new KeyRing(_account.Bundle).Seal(CoreJson.Encode(new SimPayload(1, null, "Claro", null, SimColor.Blue)), EnvelopeKind.Sim, id);
        var asked = "";
        _server.On("GET sync/changes", request =>
        {
            asked = request.Url.Query;
            var page = JsonNode.Parse(Page(5, more: false, Text("a", "Hi", 1)))!;
            page["sims"] = JsonNode.Parse($$"""[{"id":"{{id}}","payload":"{{sim}}","seq":3}]""");
            return (200, page.ToJsonString());
        });
        await using var engine = Engine(_directory);
        using var stop = new CancellationTokenSource();
        var run = engine.RunAsync(stop.Token);
        await foreach (var found in engine.Events)
        {
            Assert.False(found is SyncEvent.Arrived or SyncEvent.Missed);
            if (found is SyncEvent.Connected(true))
            {
                _server.Change(5);
            }
            else if (found is SyncEvent.InboxChanged { Inbox.Lines.Count: > 0 })
            {
                break;
            }
        }

        Assert.Equal("?since=0&limit=500", asked);
        Assert.Equal("Claro", Assert.Single(engine.Inbox.Lines).Carrier);
        Assert.Equal(new[] { "a", sent }.Order(), engine.Inbox.Conversations.SelectMany(conversation => conversation.Items).Select(item => item.Id).Order());
        await engine.PullAsync();
        Assert.Equal("?since=5&limit=500", asked);
        await stop.CancelAsync();
        await run;
        await foreach (var found in engine.Events)
        {
            Assert.False(found is SyncEvent.Arrived or SyncEvent.Missed);
        }
    }

    [Fact(Timeout = 60_000)]
    public async Task Texts_from_while_the_PC_was_off_are_counted_once()
    {
        _server.On("GET sync/changes", 200, Page(1, more: false, Text("a", "Hi", 1)));
        await using (var first = Engine(_directory))
        {
            await first.PullAsync();
        }

        // As if that was an hour ago.
        using (var db = new Database(Path.Combine(_directory, "records.sqlite")))
        {
            db.Execute("UPDATE meta SET value = value - 3600000 WHERE key = 'history_end'");
        }

        var (old, late) = (TimeSpan.FromHours(2), TimeSpan.FromMinutes(10));
        _server.On("GET sync/changes", 200, Page(5, more: false, Text("b", "Ho", 2, age: late), Text("c", "Ha", 3, age: late), Text("d", "Old", 4, age: old)));
        await using var engine = Engine(_directory);
        await engine.PullAsync();
        await engine.PullAsync();
        await foreach (var found in engine.Events)
        {
            Assert.IsNotType<SyncEvent.Arrived>(found);
            if (found is SyncEvent.Missed missed)
            {
                Assert.Equal(["b", "c"], missed.Ids.Order());
                break;
            }
        }

        await AssertSilentAsync(engine);
    }

    [Fact(Timeout = 60_000)]
    public async Task A_text_waits_for_the_server_and_keeps_its_id()
    {
        await using var engine = Engine();
        var id = await engine.SendAsync(["40404"], "Yes", null);
        Assert.Equal(id.ToLowerInvariant(), id);
        Assert.Equal(Delivery.WaitingServer, engine.Inbox.Conversations[0].Last?.Delivery);
        while (engine.IsFlushing || _server.Log.Count == 0)
        {
            await Task.Delay(5);
        }

        _server.On("POST commands", request => (201, Accept(request)));
        await engine.FlushAsync();
        var item = engine.Inbox.Conversations[0].Last;
        Assert.Equal((id, Delivery.WaitingPhone), (item?.Id, item?.Delivery));
        Assert.Equal(["POST commands", "POST commands"], _server.Log);
    }

    [Fact(Timeout = 60_000)]
    public async Task Many_texts_at_once_are_each_posted_once()
    {
        var posted = new List<string>();
        _server.On("POST commands", async request =>
        {
            await Task.Delay(1);
            lock (posted)
            {
                posted.Add(JsonNode.Parse(request.Body!)!["id"]!.GetValue<string>());
            }

            return (201, Accept(request));
        });
        await using var engine = Engine();
        var ids = await Task.WhenAll(Enumerable.Range(0, 40).Select(index => Task.Run(() => engine.SendAsync(["40404"], "Yes", index % 2))));
        while (engine.Inbox.Conversations[0].Items.Any(item => item.Delivery != Delivery.WaitingPhone))
        {
            await Task.Delay(5);
        }

        Assert.Equal(ids.Order(), posted.Order());
    }

    [Fact(Timeout = 60_000)]
    public async Task A_refused_text_says_why()
    {
        _server.On("POST commands", 400, Samples.Error("invalid_expiry"));
        await using var engine = Engine();
        await engine.SendAsync(["40404"], "Yes", null);
        await engine.FlushAsync();
        while (engine.Inbox.Conversations[0].Last?.Delivery != Delivery.Failed("invalid_expiry"))
        {
            await Task.Delay(5);
        }

        await engine.DeleteConversationAsync(engine.Inbox.Conversations[0].Id);
        Assert.Empty(engine.Inbox.Conversations);
    }

    [Fact(Timeout = 60_000)]
    public async Task A_text_that_never_left_can_be_taken_back()
    {
        await using var engine = Engine();
        engine.IsFlushing = true;
        var id = await engine.SendAsync(["40404"], "Yes", null);
        Assert.Single(engine.Inbox.Conversations);
        await engine.CancelAsync(id);
        Assert.Empty(engine.Inbox.Conversations);
        Assert.Empty(_server.Log);
    }

    [Fact(Timeout = 60_000)]
    public async Task Reading_archiving_and_deleting()
    {
        var page = Page(2, more: false, Text("a", "Hi", 1), Text("b", "Ho", 2));
        _server.On("GET sync/changes", 200, page);
        await using var engine = Engine();
        await engine.PullAsync();
        Assert.Equal(2, engine.Inbox.Unread);
        await engine.MarkReadAsync("c");
        Assert.Equal(0, engine.Inbox.Unread);
        await engine.SetArchivedAsync(true, "c");
        Assert.True(engine.Inbox.Conversations[0].IsArchived);
        await engine.SetArchivedAsync(false, "c");
        Assert.False(engine.Inbox.Conversations[0].IsArchived);
        await engine.DeleteMessageAsync("a");
        Assert.Equal([true, false], engine.Inbox.Conversations[0].Items.Select(item => item.IsDeleting));
        await engine.DeleteConversationAsync("c");
        Assert.True(engine.Inbox.Conversations[0].IsDeleting);
        _server.On("GET sync/changes", 200, Page(4, more: false, """{"id":"a","deleted":true,"seq":3}""", """{"id":"b","deleted":true,"seq":4}"""));
        await engine.PullAsync();
        Assert.Empty(engine.Inbox.Conversations);
    }

    [Fact(Timeout = 60_000)]
    public async Task Nothing_readable_is_written_to_disk()
    {
        const string Secret = "unmistakable-words";
        _server.On("GET sync/changes", 200, Page(1, more: false, Text("a", Secret, 1)));
        await using (var engine = Engine(_directory))
        {
            await engine.PullAsync();
            await engine.SendAsync(["+15550100001"], Secret, 1);
            Assert.Equal(2, engine.Inbox.Conversations.Count);
            var files = Directory.GetFiles(_directory);
            Assert.Contains(files, path => path.EndsWith("-wal", StringComparison.Ordinal));
            // The -shm file is an index of the -wal one, and Windows keeps it locked.
            foreach (var path in files.Where(path => !path.EndsWith("-shm", StringComparison.Ordinal)))
            {
                AssertUnreadable(path, Secret);
            }
        }

        AssertUnreadable(Path.Combine(_directory, "records.sqlite"), Secret);

        // A second start reads it all back.
        await using var again = Engine(_directory);
        using var stop = new CancellationTokenSource();
        var run = again.RunAsync(stop.Token);
        await foreach (var found in again.Events)
        {
            if (found is SyncEvent.InboxChanged change)
            {
                Assert.Equal(2, change.Inbox.Conversations.Count);
                break;
            }
        }

        await stop.CancelAsync();
        await run;
    }

    [Theory(Timeout = 60_000)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Unlinking_leaves_nothing_here(bool byPhone)
    {
        _server.On("GET sync/changes", 200, Page(1, more: false, Text("a", "Hi", 1)));
        _server.On("POST auth/logout", 204, "");
        await using var engine = Engine(_directory);
        var run = engine.RunAsync();
        var hasEnded = false;
        await foreach (var found in engine.Events)
        {
            hasEnded |= found is SyncEvent.Ended;
            if (found is not SyncEvent.Synced)
            {
                continue;
            }

            if (byPhone)
            {
                _server.On("GET devices", 401, Samples.Error("session_revoked"));
                engine.Reconnect();
            }
            else
            {
                await engine.UnlinkAsync();
            }
        }

        await run;
        Assert.Equal(byPhone, hasEnded);
        Assert.Null(_accounts.Load());
        Assert.Empty(Directory.GetFiles(_directory));
        Assert.Empty(engine.Inbox.Conversations);
        var error = await Assert.ThrowsAsync<ApiException>(() => engine.SendAsync(["40404"], "Yes", null));
        Assert.Equal(ApiError.SessionEnded, error.Error);
    }

    [Fact(Timeout = 60_000)]
    public async Task A_lost_connection_comes_back()
    {
        _server.On("GET sync/changes", 200, Page(1, more: false, Text("a", "Hi", 1)));
        await using var engine = Engine();
        using var stop = new CancellationTokenSource();
        var run = engine.RunAsync(stop.Token);
        var states = new List<bool>();
        await foreach (var found in engine.Events)
        {
            if (found is SyncEvent.Synced && states.Count == 1)
            {
                _server.CloseStream();
            }

            if (found is SyncEvent.Connected state)
            {
                states.Add(state.IsConnected);
                if (!state.IsConnected)
                {
                    engine.Reconnect();
                }

                if (states.Count == 3)
                {
                    break;
                }
            }
        }

        Assert.Equal([true, false, true], states);
        await stop.CancelAsync();
        await run;
    }

    [Fact(Timeout = 60_000)]
    public async Task Closing_without_cancelling_ends_the_run_and_keeps_the_account()
    {
        _server.On("GET sync/changes", 200, Page(1, more: false));
        var engine = Engine(_directory);
        var run = engine.RunAsync();
        await foreach (var found in engine.Events)
        {
            if (found is SyncEvent.Synced)
            {
                break;
            }
        }

        await engine.DisposeAsync();
        await run;
        Assert.NotNull(_accounts.Load());
        Assert.True(File.Exists(Path.Combine(_directory, "records.sqlite")));
    }

    [Theory(Timeout = 60_000)]
    [InlineData(Forgery.OtherKeys)]
    [InlineData(Forgery.MissingOldKey)]
    [InlineData(Forgery.OtherConvKey)]
    [InlineData(Forgery.NotABundle)]
    [InlineData(Forgery.ForAnotherDevice)]
    public async Task A_forged_key_is_refused_and_says_so(Forgery forgery)
    {
        var made = Base64Url.Encode(new byte[32]);
        var old = _account.Bundle.Keys["1"];
        var forged = _account.Bundle with { Epoch = 2, Keys = new Dictionary<string, string> { ["1"] = old, ["2"] = made } };
        forged = forgery switch
        {
            Forgery.OtherKeys => forged with { Keys = new Dictionary<string, string> { ["1"] = made, ["2"] = made } },
            Forgery.MissingOldKey => forged with { Keys = new Dictionary<string, string> { ["2"] = made } },
            Forgery.OtherConvKey => forged with { ConvKey = made },
            _ => forged,
        };
        Rotate(forgery == Forgery.NotABundle ? "{}"u8.ToArray() : CoreJson.Encode(forged), forgery == Forgery.ForAnotherDevice ? Samples.Account() : _account);
        _server.On("GET sync/changes", 200, Page(1, more: false, Text("a", "Hi", 1, forged)));
        await using var engine = Engine();
        await engine.PullAsync();
        Assert.Equal(_account.Bundle, engine.Ring.Bundle);
        Assert.Equal(_account, _accounts.Load());
        Assert.Empty(engine.Inbox.Conversations);
        Assert.True(await RefusalAsync(engine));
    }

    [Fact(Timeout = 60_000)]
    public async Task A_good_key_after_a_refused_one_clears_the_notice()
    {
        var made = Base64Url.Encode(new byte[32]);
        var good = _account.Bundle with { Epoch = 2, Keys = new Dictionary<string, string>(_account.Bundle.Keys) { ["2"] = made } };
        _server.On("GET sync/changes", 200, Page(1, more: false, Text("a", "Hi", 1, good)));
        await using var engine = Engine();
        Rotate(CoreJson.Encode(good with { ConvKey = made }), _account);
        await engine.PullAsync();
        Assert.True(await RefusalAsync(engine));
        Rotate(CoreJson.Encode(good), _account);
        await engine.PullAsync();
        Assert.False(await RefusalAsync(engine));
        Assert.Equal(good, engine.Ring.Bundle);
        Assert.Equal(good, _accounts.Load()?.Bundle);
        Assert.Single(engine.Inbox.Conversations);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    /// <summary>What is left to read has nothing to tell the user.</summary>
    private static async Task AssertSilentAsync(SyncEngine engine)
    {
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();
        await engine.RunAsync(stop.Token);
        await foreach (var found in engine.Events)
        {
            Assert.False(found is SyncEvent.Arrived or SyncEvent.Missed);
        }
    }

    private static async Task<bool?> RefusalAsync(SyncEngine engine)
    {
        await foreach (var found in engine.Events)
        {
            if (found is SyncEvent.KeyRefused refused)
            {
                return refused.IsRefused;
            }
        }

        return null;
    }

    private static string Accept(ApiRequest request)
    {
        var body = JsonNode.Parse(request.Body!)!.AsObject();
        body["state"] = "queued";
        body["createdAt"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        body["deviceId"] = "device";
        body["seq"] = 7;
        body["errorCode"] = null;
        body["messageId"] = null;
        return body.ToJsonString();
    }

    private static void AssertUnreadable(string path, string secret)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var data = new MemoryStream();
        file.CopyTo(data);
        Assert.True(data.Length > 0);
        foreach (var text in (string[])[secret, "5550100001"])
        {
            Assert.Equal(-1, data.ToArray().AsSpan().IndexOf(Encoding.UTF8.GetBytes(text)));
        }
    }

    private static string Page(int seq, bool more, params string[] messages) =>
        $$"""{"messages":[{{string.Join(',', messages)}}],"contacts":[],"commands":[],"seq":{{seq}},"hasMore":{{(more ? "true" : "false")}}}""";

    /// <summary>Answers <c>GET keys/me</c> with this bundle, wrapped for the account's PC as the phone does.</summary>
    private void Rotate(byte[] json, Account account)
    {
        using var key = account.OpenDeviceKey();
        var wrapped = Wrap.Seal(json, Base64Url.Encode(key.PublicKey), WrapContext.Rotate(account.DeviceId, 2));
        _server.On("GET keys/me", 200, JsonSerializer.Serialize(new { epoch = 2, publicKey = wrapped.PublicKey, wrapped = wrapped.Wrapped }));
    }

    private string Text(string id, string body, int seq, AccountBundle? bundle = null, TimeSpan age = default)
    {
        var payload = CoreJson.Encode(new MessagePayload { Addresses = ["40404"], From = "40404", Body = body, Sim = 1 });
        return Encoding.UTF8.GetString(CoreJson.Encode(new Message
        {
            Id = id,
            ConversationId = "c",
            Direction = Direction.Incoming,
            At = (DateTimeOffset.UtcNow - age).ToUnixTimeMilliseconds(),
            Read = false,
            Status = MessageStatus.Received,
            Payload = new KeyRing(bundle ?? _account.Bundle).Seal(payload, EnvelopeKind.Message, id),
            Seq = seq,
        }));
    }

    private SyncEngine Engine(string? directory = null)
    {
        _server.On("GET devices", 200, """{"devices":[],"epoch":1}""");
        return new(_account, new ApiClient(Samples.Server, _server, _accounts, _account), directory);
    }
}

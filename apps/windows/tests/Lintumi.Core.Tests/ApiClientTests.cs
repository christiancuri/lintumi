using System.Collections.Concurrent;
using System.Text;

namespace Lintumi.Core.Tests;

public sealed class ApiClientTests
{
    private readonly FakeServer _server = new();
    private readonly ConcurrentQueue<TimeSpan> _waits = new();

    [Fact]
    public async Task Refreshes_once_for_many_calls_and_stores_first()
    {
        var accounts = new MemoryAccounts(Samples.Account());
        Guard("a2");
        _server.On("POST auth/refresh", async _ =>
        {
            await Task.Delay(30);
            return (200, Samples.Session("a2", "r2"));
        });
        var api = Client(accounts);
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Me(api)));
        Assert.Single(_server.Log, "POST auth/refresh");
        Assert.Equal("r2", accounts.Load()?.RefreshToken);
        Assert.Equal(1, accounts.Saves);
    }

    [Fact]
    public async Task A_lost_answer_is_asked_again_after_ten_seconds()
    {
        Guard("a2");
        _server.On("POST auth/refresh", _ => _waits.IsEmpty ? (409, Samples.Error("refresh_conflict")) : (200, Samples.Session("a2", "r2")));
        await Me(Client(new(Samples.Account())));
        Assert.Equal([TimeSpan.FromSeconds(10)], _waits);
    }

    [Fact]
    public async Task A_session_stored_by_another_is_used_at_once()
    {
        var account = Samples.Account();
        var accounts = new MemoryAccounts(account);
        Guard("a2");
        _server.On("POST auth/refresh", _ =>
        {
            accounts.Save(account with { AccessToken = "a2", RefreshToken = "r2" });
            return (409, Samples.Error("refresh_conflict"));
        });
        await Me(Client(accounts));
        Assert.Empty(_waits);
    }

    [Fact]
    public async Task A_lost_claim_answer_asks_for_a_new_code()
    {
        var asked = "";
        _server.On("POST pairings", request =>
        {
            asked = Encoding.UTF8.GetString(request.Body!);
            return (201, """{"id":"p1","pollToken":"t","expiresAt":9999999999999}""");
        });
        _server.On("POST pairings/p1/claim", 202, """{"state":"pending"}""");
        var linker = new Linker(Samples.Server, _server, new MemoryAccounts());
        var offer = await linker.OfferAsync(" " + new string('x', 79) + "\U0001F426");
        Assert.Contains("\"kind\":\"windows\"", asked, StringComparison.Ordinal);
        Assert.Contains("\"name\":\"" + new string('x', 79) + "\"", asked, StringComparison.Ordinal);
        Assert.DoesNotContain(Base64Url.Encode(offer.Link.Secret), asked, StringComparison.Ordinal);
        Assert.Null(await linker.ClaimAsync(offer));
        _server.On("POST pairings/p1/claim", 409, Samples.Error("pairing_used"));
        await Assert.ThrowsAsync<CodeSpentException>(() => linker.ClaimAsync(offer));
    }

    [Theory]
    [InlineData("session_revoked")]
    [InlineData("unauthorized")]
    public async Task A_revoked_session_ends(string code)
    {
        _server.On("GET me", 401, Samples.Error(code));
        await Ends(Client(new(Samples.Account())));
    }

    [Fact]
    public async Task Only_the_server_can_end_a_session()
    {
        var api = Client(new(Samples.Account()));
        _server.On("GET me", 401, Samples.Error("token_expired"));
        _server.On("POST auth/refresh", 502, "<html>");
        var error = await Assert.ThrowsAsync<ApiException>(() => Me(api));
        Assert.Equal((ApiError.Server, 502, "unknown"), (error.Error, error.Status, error.Code));
        _server.On("POST auth/refresh", 401, Samples.Error("invalid_refresh_token"));
        await Ends(api);
    }

    [Fact]
    public async Task A_refresh_on_its_way_does_not_bring_back_a_forgotten_account()
    {
        var accounts = new MemoryAccounts(Samples.Account());
        var api = Client(accounts);
        var asked = new TaskCompletionSource();
        var answer = new TaskCompletionSource<(int, string)>();
        Guard("a2");
        _server.On("POST auth/refresh", _ =>
        {
            asked.SetResult();
            return answer.Task;
        });
        var call = Me(api);
        await asked.Task;
        await api.ForgetAsync();
        answer.SetResult((200, Samples.Session("a2", "r2")));
        Assert.Equal(ApiError.SessionEnded, (await Assert.ThrowsAsync<ApiException>(() => call)).Error);
        Assert.Null(accounts.Load());
    }

    [Fact]
    public async Task Leaving_does_not_stop_the_refresh()
    {
        var accounts = new MemoryAccounts(Samples.Account());
        var api = Client(accounts);
        var asked = new TaskCompletionSource();
        var answer = new TaskCompletionSource<(int, string)>();
        Guard("a2");
        _server.On("POST auth/refresh", _ =>
        {
            asked.SetResult();
            return answer.Task;
        });
        using var stop = new CancellationTokenSource();
        var call = api.SendAsync("GET", "me", cancellation: stop.Token);
        await asked.Task;
        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
        answer.SetResult((200, Samples.Session("a2", "r2")));
        await Me(api);
        Assert.Equal("r2", accounts.Load()?.RefreshToken);
        Assert.Single(_server.Log, "POST auth/refresh");
    }

    [Theory]
    [InlineData("http://lintumi.example")]
    [InlineData("ftp://localhost")]
    public void Only_this_pc_may_do_without_https(string server) =>
        Assert.Throws<ArgumentException>(() => new ApiClient(new(server), _server, new MemoryAccounts(), null));

    [Fact]
    public void Parses_events_in_any_pieces()
    {
        const string Text = ": ping\n\nevent: change\ndata: {\"seq\":4}\n\nevent: phone\r\ndata:x\r\ndata: ú\r\n\r\nevent: none\n\n";
        var bytes = Encoding.UTF8.GetBytes(Text);
        for (var size = 1; size <= bytes.Length; size++)
        {
            var parser = new EventParser();
            var events = bytes.Chunk(size).SelectMany(chunk => parser.Push(chunk)).ToList();
            Assert.Equal([new("change", "{\"seq\":4}"), new("phone", "x\nú")], events);
        }
    }

    [Fact]
    public void An_endless_event_is_refused()
    {
        var parser = new EventParser();
        Assert.Throws<ApiException>(() =>
        {
            for (var index = 0; index < 100; index++)
            {
                parser.Push(new byte[64 * 1024]);
            }
        });
    }

    [Fact]
    public void Changes_skip_what_they_cannot_read()
    {
        const string Json = """
            {"messages":[{"id":"a","deleted":true,"seq":1},{"id":"b","direction":"sideways"},7,null],
            "contacts":[{"id":"c","payload":"p","seq":2},{"id":"d","payload":null,"seq":2}],
            "commands":[{"id":"e"}],"seq":2,"hasMore":false}
            """;
        var changes = CoreJson.Decode<Changes>(Encoding.UTF8.GetBytes(Json));
        Assert.Equal([new("a", null)], changes.Messages);
        Assert.Equal(["c"], changes.Contacts.Select(change => change.Id));
        Assert.Empty(changes.Commands);
    }

    [Fact]
    public void Payloads_are_written_as_the_contract_wants()
    {
        Assert.Equal("""{"addresses":["40404"],"body":"Olá","sim":null}""", Json(new SendPayload(["40404"], "Olá")));
        Assert.Equal("""{"messageIds":["a"]}""", Json(new DeletePayload { MessageIds = ["a"] }));
        Assert.Equal("""{"conversationId":"c"}""", Json(new DeletePayload { ConversationId = "c" }));
        Assert.Equal("""{"conversationId":"c","upTo":5}""", Json(new MarkReadPayload("c", 5)));
    }

    private static string Json<T>(T value) => Encoding.UTF8.GetString(CoreJson.Encode(value));

    private static Task Me(ApiClient api) => api.SendAsync("GET", "me");

    private static async Task Ends(ApiClient api) =>
        Assert.Equal(ApiError.SessionEnded, (await Assert.ThrowsAsync<ApiException>(() => Me(api))).Error);

    private ApiClient Client(MemoryAccounts accounts) => new(Samples.Server, _server, accounts, accounts.Load(), pause =>
    {
        _waits.Enqueue(pause);
        return Task.CompletedTask;
    });

    /// <summary>Accepts only the newest access token.</summary>
    private void Guard(string token) =>
        _server.On("GET me", request => request.AccessToken == token ? (200, "{}") : (401, Samples.Error("token_expired")));
}

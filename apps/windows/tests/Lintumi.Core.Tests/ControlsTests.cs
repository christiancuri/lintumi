using System.Net;
using System.Text.Json;
using Lintumi.TestServer;

namespace Lintumi.Core.Tests;

/// <summary>What a person or a script types to drive the stand-in.</summary>
public sealed class ControlsTests : IAsyncLifetime, IDisposable
{
    private readonly HttpTransport _transport = new();
    private readonly HttpClient _curl = new();
    private readonly AccountStore _accounts = new(new MemorySecretStore());
    private Host _host = null!;
    private PretendPhone _phone = null!;

    public async Task InitializeAsync()
    {
        _host = await Host.StartAsync();
        _phone = await PretendPhone.RegisterAsync(_host.Address, _transport);
        _phone.GoOnline();
        _host.Controls = new Controls(_host, _phone).RunAsync;
    }

    public async Task DisposeAsync()
    {
        await _phone.GoOfflineAsync();
        _phone.Dispose();
        await _host.DisposeAsync();
    }

    public void Dispose()
    {
        _transport.Dispose();
        _curl.Dispose();
    }

    [Fact(Timeout = 60_000)]
    public async Task Drives_the_app_from_lines()
    {
        var account = await LinkAsync();
        await using var engine = new SyncEngine(account, new ApiClient(_host.Address, _transport, _accounts, account), directory: null);
        var run = engine.RunAsync();
        await using var events = engine.Events.GetAsyncEnumerator();
        await NextAsync<SyncEvent.Synced>(events);

        var code = await SayAsync("code --sim 2");
        var arrived = (await NextAsync<SyncEvent.Arrived>(events)).Item;
        Assert.Equal((code, 2), (arrived.Code, arrived.Sim));
        await SayAsync("text --from +15550100007 --file See the notes");
        arrived = (await NextAsync<SyncEvent.Arrived>(events)).Item;
        Assert.Equal(("+15550100007", "See the notes"), (arrived.From, arrived.Body));
        Assert.Equal(SampleData.Document().Bytes, await engine.AttachmentAsync(Assert.Single(arrived.Attachments).Id));

        // It waits while the phone does not answer.
        await SayAsync("hold");
        var id = await engine.SendAsync([SampleData.Marina], "Olá & <tchau>", 1);
        while (_host.Api.CommandStates().Count == 0)
        {
            await Task.Delay(20);
        }

        Assert.Equal("[]", await SayAsync("commands"));
        await SayAsync("deliver");
        using var commands = JsonDocument.Parse(await SayAsync("commands"));
        var sent = Assert.Single(commands.RootElement.EnumerateArray());
        Assert.Equal((id, "send", "delivered", "Olá & <tchau>"), (Text(sent, "id"), Text(sent, "type"), Text(sent, "state"), Text(sent, "body")));

        // The session runs out: the app goes on with a new one.
        await SayAsync("tokens");
        await SayAsync("server down");
        while ((await NextAsync<SyncEvent.Connected>(events)).IsConnected)
        {
            // Not lost yet.
        }

        await SayAsync("server on");
        engine.Reconnect();
        while (!(await NextAsync<SyncEvent.Connected>(events)).IsConnected)
        {
            engine.Reconnect();
        }

        Assert.NotEqual(account.RefreshToken, _accounts.Load()?.RefreshToken);
        await SayAsync("unlink");
        await NextAsync<SyncEvent.Ended>(events);
        await run;
    }

    [Fact]
    public async Task Refuses_what_it_does_not_know()
    {
        foreach (var line in new[] { "", "dance", "text --sim 3 hi", "text --colour red", "server maybe", "pace -1", "lintumi://link?id=a" })
        {
            using var answer = await _curl.PostAsync(new Uri(_host.Address, "/test"), new StringContent(line));
            Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        }
    }

    [Fact]
    public async Task Silent_server_takes_requests_and_does_not_answer()
    {
        await SayAsync("server silent");
        using var limit = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _curl.GetAsync(new Uri(_host.Address, "/api/v1/me"), limit.Token));
        await SayAsync("server on");
        using var answer = await _curl.GetAsync(new Uri(_host.Address, "/api/v1/me"));
        Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode);
    }

    private static string? Text(JsonElement value, string name) => value.GetProperty(name).GetString();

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

    private async Task<Account> LinkAsync()
    {
        var linker = new Linker(_host.Address, _transport, _accounts);
        var offer = await linker.OfferAsync("Test PC");
        Assert.StartsWith("linked ", await SayAsync(offer.Link.Text), StringComparison.Ordinal);
        return (await linker.ClaimAsync(offer))!;
    }

    private async Task<string> SayAsync(string line)
    {
        using var answer = await _curl.PostAsync(new Uri(_host.Address, "/test"), new StringContent(line));
        var text = (await answer.Content.ReadAsStringAsync()).Trim();
        Assert.True(answer.IsSuccessStatusCode, text);
        return text;
    }
}

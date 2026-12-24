using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Channels;

namespace Lintumi.Core.Tests;

internal sealed class MemoryAccounts(Account? value = null) : IAccountStore
{
    private readonly Lock _lock = new();
    private Account? _value = value;

    public int Saves { get; private set; }

    public Account? Load()
    {
        lock (_lock)
        {
            return _value;
        }
    }

    public void Save(Account account)
    {
        lock (_lock)
        {
            _value = account;
            Saves++;
        }
    }

    public void Delete()
    {
        lock (_lock)
        {
            _value = null;
        }
    }
}

/// <summary>Answers requests with closures, by "METHOD path".</summary>
internal sealed class FakeServer : ITransport
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Func<ApiRequest, Task<(int Status, string Body)>>> _routes = [];
    private readonly List<string> _log = [];
    private Channel<byte[]>? _stream;

    public IReadOnlyList<string> Log
    {
        get
        {
            lock (_lock)
            {
                return [.. _log];
            }
        }
    }

    public void On(string route, int status, string body) => On(route, _ => (status, body));

    public void On(string route, Func<ApiRequest, (int Status, string Body)> answer) => On(route, request => Task.FromResult(answer(request)));

    public void On(string route, Func<ApiRequest, Task<(int Status, string Body)>> answer)
    {
        lock (_lock)
        {
            _routes[route] = answer;
        }
    }

    public async Task<ApiResponse> SendAsync(ApiRequest request, CancellationToken cancellation = default)
    {
        var route = $"{request.Method} {request.Url.AbsolutePath.Replace("/api/v1/", "", StringComparison.Ordinal)}";
        Func<ApiRequest, Task<(int Status, string Body)>>? answer;
        lock (_lock)
        {
            _log.Add(route);
            answer = _routes.GetValueOrDefault(route);
        }

        if (answer is null)
        {
            throw new HttpRequestException("not connected");
        }

        var (status, body) = await answer(request).WaitAsync(cancellation);
        return new(status, Encoding.UTF8.GetBytes(body));
    }

    public Task<ILiveResponse> OpenStreamAsync(ApiRequest request, CancellationToken cancellation = default)
    {
        var stream = Channel.CreateUnbounded<byte[]>();
        stream.Writer.TryWrite(Encoding.UTF8.GetBytes(
            "event: phone\ndata: {\"online\":false,\"lastSeenAt\":1}\n\nevent: change\ndata: {\"seq\":0}\n\n"));
        lock (_lock)
        {
            _log.Add("GET events");
            _stream = stream;
        }

        return Task.FromResult<ILiveResponse>(new Live(stream.Reader));
    }

    public void Change(int seq)
    {
        lock (_lock)
        {
            _stream?.Writer.TryWrite(Encoding.UTF8.GetBytes($"event: change\ndata: {{\"seq\":{seq}}}\n\n"));
        }
    }

    public void CloseStream()
    {
        lock (_lock)
        {
            _stream?.Writer.TryComplete();
        }
    }

    private sealed class Live(ChannelReader<byte[]> reader) : ILiveResponse
    {
        public int Status => 200;

        public async IAsyncEnumerable<byte[]> ReadAsync([EnumeratorCancellation] CancellationToken cancellation = default)
        {
            await foreach (var chunk in reader.ReadAllAsync(cancellation))
            {
                yield return chunk;
            }
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

internal static class Samples
{
    public static readonly Uri Server = new("http://localhost:1");

    /// <summary>An account with the first key only.</summary>
    public static Account Account()
    {
        using var key = AgreementKey.Create();
        var bundle = Vectors.Load().Bundle;
        return new Account
        {
            UserId = "u",
            Email = "test@example.com",
            DeviceId = "device",
            AccessToken = "a1",
            RefreshToken = "r1",
            Bundle = bundle with { Epoch = 1, Keys = new Dictionary<string, string> { ["1"] = bundle.Keys["1"] } },
            DeviceKey = Base64Url.Encode(key.ExportPkcs8()),
        };
    }

    public static string Session(string access, string refresh) =>
        $$$"""
        {"accessToken":"{{{access}}}","refreshToken":"{{{refresh}}}","user":{"id":"u","email":"test@example.com"},
        "device":{"id":"device","kind":"windows","name":"PC","createdAt":1,"lastSeenAt":1,"current":true,"pushEnabled":false}}
        """;

    public static string Error(string code) => "{\"error\":{\"code\":\"" + code + "\"}}";
}

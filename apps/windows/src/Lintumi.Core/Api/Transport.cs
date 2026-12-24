using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Lintumi.Core;

/// <summary>A request that can be sent again.</summary>
public sealed record ApiRequest(string Method, Uri Url)
{
    /// <summary>JSON.</summary>
    public byte[]? Body { get; init; }

    public string? AccessToken { get; init; }

    public override string ToString() => $"{Method} {Url.AbsolutePath}";
}

/// <param name="Epoch">The header <c>x-lintumi-epoch</c> of an attachment.</param>
public sealed record ApiResponse(int Status, byte[] Body, string? Epoch = null);

/// <summary>An answer that arrives in pieces, until the server closes it.</summary>
public interface ILiveResponse : IAsyncDisposable
{
    int Status { get; }

    IAsyncEnumerable<byte[]> ReadAsync(CancellationToken cancellation = default);
}

/// <summary>The network, so tests can stand in for the server.</summary>
public interface ITransport
{
    Task<ApiResponse> SendAsync(ApiRequest request, CancellationToken cancellation = default);

    Task<ILiveResponse> OpenStreamAsync(ApiRequest request, CancellationToken cancellation = default);
}

public sealed class HttpTransport : ITransport, IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>The server pings every 20 seconds: silence for longer means that it is gone.</summary>
    private static readonly TimeSpan Silence = TimeSpan.FromSeconds(50);

    private readonly HttpClient _client = Client(DecompressionMethods.All);

    /// <summary>For events, which compression could hold back.</summary>
    private readonly HttpClient _liveClient = Client(DecompressionMethods.None);

    public async Task<ApiResponse> SendAsync(ApiRequest request, CancellationToken cancellation = default)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(Timeout);
        try
        {
            using var message = Message(request);
            using var response = await _client.SendAsync(message, HttpCompletionOption.ResponseContentRead, limit.Token).ConfigureAwait(false);
            var body = await response.Content.ReadAsByteArrayAsync(limit.Token).ConfigureAwait(false);
            var epoch = response.Headers.TryGetValues("x-lintumi-epoch", out var values) ? values.FirstOrDefault() : null;
            return new((int)response.StatusCode, body, epoch);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new TimeoutException();
        }
    }

    public async Task<ILiveResponse> OpenStreamAsync(ApiRequest request, CancellationToken cancellation = default)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(Silence);
        try
        {
            using var message = Message(request);
            message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
            var response = await _liveClient.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
            return new LiveResponse(response);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new TimeoutException();
        }
    }

    public void Dispose()
    {
        _client.Dispose();
        _liveClient.Dispose();
    }

    private static HttpClient Client(DecompressionMethods decompression)
    {
        // The API never redirects, and a token must not follow one.
        var client = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            AutomaticDecompression = decompression,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectTimeout = TimeSpan.FromSeconds(15),
        });
        client.Timeout = System.Threading.Timeout.InfiniteTimeSpan;
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0";
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("lintumi-windows", version));
        return client;
    }

    private static HttpRequestMessage Message(ApiRequest request)
    {
        var message = new HttpRequestMessage(new HttpMethod(request.Method), request.Url);
        if (request.AccessToken is { } token)
        {
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (request.Body is { } body)
        {
            message.Content = new ByteArrayContent(body);
            message.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        }

        return message;
    }

    private sealed class LiveResponse(HttpResponseMessage response) : ILiveResponse
    {
        public int Status => (int)response.StatusCode;

        public async IAsyncEnumerable<byte[]> ReadAsync([EnumeratorCancellation] CancellationToken cancellation = default)
        {
            var stream = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
            var buffer = new byte[16 * 1024];
            while (true)
            {
                int count;
                using (var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
                {
                    limit.CancelAfter(Silence);
                    try
                    {
                        count = await stream.ReadAsync(buffer, limit.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
                    {
                        throw new TimeoutException();
                    }
                }

                if (count == 0)
                {
                    yield break;
                }

                yield return buffer[..count];
            }
        }

        public ValueTask DisposeAsync()
        {
            response.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}

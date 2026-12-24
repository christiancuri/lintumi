using System.Text.Json;

namespace Lintumi.Core;

/// <summary>
/// Talks to the API with this PC's session. One refresh at a time, always stored before it is used. Safe to call from any
/// thread: everything runs on its queue.
/// </summary>
public sealed class ApiClient
{
    private const int RefreshAttempts = 4;

    private readonly SerialQueue _queue = new();
    private readonly string _base;
    private readonly ITransport _transport;
    private readonly IAccountStore _store;
    private readonly Func<TimeSpan, Task> _pause;
    private Account? _account;
    private Task? _refreshing;

    /// <param name="server">https, or http on this PC.</param>
    /// <param name="account">Null while linking.</param>
    public ApiClient(Uri server, ITransport transport, IAccountStore store, Account? account, Func<TimeSpan, Task>? pause = null)
    {
        if (server.Scheme != Uri.UriSchemeHttps && !(server.Scheme == Uri.UriSchemeHttp && server.IsLoopback))
        {
            throw new ArgumentException("The server needs https.", nameof(server));
        }

        _base = server.AbsoluteUri.TrimEnd('/') + "/api/v1/";
        _transport = transport;
        _store = store;
        _account = account;
        _pause = pause ?? Task.Delay;
    }

    internal Task UpdateAsync(AccountBundle bundle) => _queue.InvokeAsync(() =>
    {
        var next = (_account ?? throw ApiException.SessionEnded()) with { Bundle = bundle };
        _store.Save(next);
        _account = next;
    });

    /// <summary>Drops the account for good. A refresh that is on its way can no longer store it again.</summary>
    internal Task ForgetAsync() => _queue.InvokeAsync(() =>
    {
        _account = null;
        _store.Delete();
    });

    internal async Task<T> CallAsync<T>(string method, string path, object? body = null, bool auth = true, CancellationToken cancellation = default)
    {
        var response = await SendAsync(method, path, body, auth, cancellation);
        return CoreJson.Decode<T>(response.Body);
    }

    /// <param name="path">After <c>/api/v1/</c>, with its query.</param>
    internal Task<ApiResponse> SendAsync(
        string method, string path, object? body = null, bool auth = true, CancellationToken cancellation = default)
    {
        var request = new ApiRequest(method, new Uri(_base + path)) { Body = body is null ? null : CoreJson.Encode(body) };
        return _queue.RunAsync(() => SendOnQueueAsync(request, auth, cancellation));
    }

    /// <summary>Opens the event stream.</summary>
    internal Task<ILiveResponse> EventsAsync(CancellationToken cancellation) => _queue.RunAsync(() => AuthorizedAsync(
        new ApiRequest("GET", new Uri(_base + "events")),
        auth: true,
        async request =>
        {
            var stream = await _transport.OpenStreamAsync(request, cancellation);
            if (stream.Status == 200)
            {
                return (stream, stream.Status, []);
            }

            await using (stream)
            {
                var body = new List<byte>();
                await foreach (var chunk in stream.ReadAsync(cancellation))
                {
                    body.AddRange(chunk);
                    if (body.Count > 64 * 1024)
                    {
                        break;
                    }
                }

                // Any 2xx but 200 has no events in it.
                return stream.Status is > 200 and < 300 ? throw ApiException.BadResponse() : (stream, stream.Status, body.ToArray());
            }
        },
        cancellation));

    private static ApiException ErrorOf(int status, byte[] body)
    {
        // Only the API's own codes count: a proxy's 401 page must not unlink the PC.
        var code = "unknown";
        try
        {
            code = CoreJson.Decode<ErrorBody>(body).Error.Code;
        }
        catch (JsonException)
        {
            // Not from the API.
        }

        return ApiException.Server(status, code);
    }

    private Task<ApiResponse> SendOnQueueAsync(ApiRequest request, bool auth, CancellationToken cancellation) =>
        AuthorizedAsync(request, auth, async prepared =>
        {
            var response = await _transport.SendAsync(prepared, cancellation);
            return (response, response.Status, response.Body);
        }, cancellation);

    private async Task<T> AuthorizedAsync<T>(
        ApiRequest request, bool auth, Func<ApiRequest, Task<(T Answer, int Status, byte[] Body)>> send, CancellationToken cancellation)
    {
        for (var attempt = 0; ; attempt++)
        {
            string? used = null;
            if (auth)
            {
                used = (_account ?? throw ApiException.SessionEnded()).AccessToken;
                request = request with { AccessToken = used };
            }

            var (answer, status, body) = await send(request);
            if (status is >= 200 and < 300)
            {
                return answer;
            }

            var error = ErrorOf(status, body);
            if (!auth || status != 401)
            {
                throw error;
            }

            if (error.Code is "unauthorized" or "session_revoked")
            {
                throw ApiException.SessionEnded();
            }

            if (attempt > 0)
            {
                throw error;
            }

            if (_account?.AccessToken == used)
            {
                await RefreshAsync().WaitAsync(cancellation);
            }
        }
    }

    /// <summary>Not cancelled with the call that started it: a swapped token must be stored.</summary>
    private Task RefreshAsync()
    {
        if (_refreshing is null)
        {
            _refreshing = RefreshOnceAsync();
            // Everyone who waits may have left when it fails.
            _ = _refreshing.ContinueWith(
                task => _ = task.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        }

        return _refreshing;
    }

    private async Task RefreshOnceAsync()
    {
        // So that _refreshing is set before this can end.
        await Task.Yield();
        try
        {
            await SwapTokenAsync();
        }
        finally
        {
            _refreshing = null;
        }
    }

    private async Task SwapTokenAsync()
    {
        for (var attempt = 1; ; attempt++)
        {
            var token = (_account ?? throw ApiException.SessionEnded()).RefreshToken;
            try
            {
                var body = CoreJson.Encode(new Dictionary<string, string> { ["refreshToken"] = token });
                var request = new ApiRequest("POST", new Uri(_base + "auth/refresh")) { Body = body };
                var response = await SendOnQueueAsync(request, auth: false, CancellationToken.None);
                var session = CoreJson.Decode<Session>(response.Body);
                var next = (_account ?? throw ApiException.SessionEnded()) with
                {
                    AccessToken = session.AccessToken,
                    RefreshToken = session.RefreshToken,
                };
                // Stored first: until the new session is used, the old token still works.
                _store.Save(next);
                _account = next;
                return;
            }
            catch (ApiException error) when (error.Status == 409 && attempt < RefreshAttempts)
            {
                // Somebody else may have stored the new session. If not, its answer got lost, and the server takes the same
                // token again after 10 seconds.
                if (_account is not null && _store.Load() is { } stored && stored.RefreshToken != token)
                {
                    _account = stored;
                    return;
                }

                await _pause(TimeSpan.FromSeconds(10));
            }
            catch (ApiException error) when (error is { Status: 401, Code: "invalid_refresh_token" })
            {
                throw ApiException.SessionEnded();
            }
        }
    }
}

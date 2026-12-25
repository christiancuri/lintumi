using System.Net;
using System.Text;
using System.Text.Json;
using Lintumi.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Lintumi.TestServer;

/// <summary>How the server treats linked devices. The pretend phone always gets through.</summary>
internal enum ServerMode
{
    On,

    /// <summary>Takes requests and never answers.</summary>
    Silent,

    /// <summary>503, as while it restarts.</summary>
    Down,
}

/// <summary>The stand-in on a port of this machine only.</summary>
internal sealed class Host : IAsyncDisposable
{
    private const int LargestAttachment = 5 * 1024 * 1024;
    private static readonly TimeSpan PingEvery = TimeSpan.FromSeconds(20);

    private readonly WebApplication _app;
    private readonly Action<string>? _log;
    private volatile ServerMode _mode;

    private Host(int port, Action<string>? log)
    {
        _log = log;
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Limits.MaxRequestBodySize = 32 * 1024 * 1024;
            if (port == 0)
            {
                options.Listen(IPAddress.Loopback, 0);
            }
            else
            {
                options.ListenLocalhost(port);
            }
        });
        builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(1));
        _app = builder.Build();
        _app.Use(GuardAsync);
        Map();
    }

    public StandIn Api { get; } = new();

    public Uri Address { get; private set; } = null!;

    public ServerMode Mode
    {
        get => _mode;
        set
        {
            _mode = value;
            if (value != ServerMode.On)
            {
                Api.DropStreams();
            }
        }
    }

    /// <summary>Ctrl+C, or the system asked the process to end.</summary>
    public CancellationToken Stopping => _app.Lifetime.ApplicationStopping;

    /// <summary>Answers lines sent to <c>POST /test</c>. The answer starts with <c>{</c> or <c>[</c> when it is JSON.</summary>
    public Func<string, Task<string>>? Controls { get; set; }

    /// <param name="port">0 for any that is free.</param>
    public static async Task<Host> StartAsync(int port = 0, Action<string>? log = null)
    {
        var host = new Host(port, log);
        await host._app.StartAsync();
        var address = host._app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        host.Address = new Uri(address);
        return host;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    private static async Task<T> ReadAsync<T>(HttpContext context)
    {
        if (!context.Request.HasJsonContentType())
        {
            throw new Refusal(415, "unsupported_media_type");
        }

        return CoreJson.Decode<T>(await BytesAsync(context, int.MaxValue));
    }

    private static async Task<byte[]> BytesAsync(HttpContext context, int most)
    {
        using var body = new MemoryStream();
        await context.Request.Body.CopyToAsync(body, context.RequestAborted);
        return body.Length <= most ? body.ToArray() : throw new Refusal(413, "payload_too_large");
    }

    private static async Task AnswerAsync(HttpContext context, object value, int status = 200)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.Body.WriteAsync(CoreJson.Encode(value), context.RequestAborted);
    }

    private static Task NothingAsync(HttpContext context)
    {
        context.Response.StatusCode = 204;
        return Task.CompletedTask;
    }

    private static string Id(HttpContext context) => (string)context.Request.RouteValues["id"]!;

    private static T Query<T>(HttpContext context, string name, T otherwise)
        where T : struct, IParsable<T>
    {
        var text = context.Request.Query[name].ToString();
        return text.Length == 0 ? otherwise
            : T.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : throw new Refusal(400, "invalid_request");
    }

    private async Task GuardAsync(HttpContext context, RequestDelegate next)
    {
        var request = context.Request;
        try
        {
            if (_mode != ServerMode.On && request.Path.StartsWithSegments("/api") && !Api.IsPhone(request.Headers.Authorization))
            {
                if (_mode == ServerMode.Silent)
                {
                    await Task.Delay(Timeout.Infinite, context.RequestAborted);
                }

                throw new Refusal(503, "internal_error");
            }

            await next(context);
        }
        catch (Refusal refusal) when (!context.Response.HasStarted)
        {
            await AnswerAsync(context, new { error = new { refusal.Code } }, refusal.Status);
        }
        catch (JsonException) when (!context.Response.HasStarted)
        {
            await AnswerAsync(context, new { error = new { code = "invalid_request" } }, 400);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client left.
        }

        // Neither tokens nor bodies: paths hold ids only.
        _log?.Invoke($"{request.Method} {request.Path}{request.QueryString} {context.Response.StatusCode}");
    }

    private void Map()
    {
        _app.MapGet("/health", context => AnswerAsync(context, new { ok = true, version = "test" }));
        _app.MapPost("/test", TestAsync);
        _app.MapFallback(_ => throw new Refusal(404, "not_found"));

        Public("POST", "auth/register", async context => await AnswerAsync(context, Api.Register(await ReadAsync<RegisterBody>(context)), 201));
        Public("POST", "auth/refresh", async context => await AnswerAsync(context, Api.Refresh(await ReadAsync<RefreshBody>(context))));
        Public("POST", "pairings", async context => await AnswerAsync(context, Api.CreatePairing(await ReadAsync<PairingBody>(context)), 201));
        Public("POST", "pairings/{id}/claim", async context =>
        {
            var claimed = Api.Claim(Id(context), await ReadAsync<ClaimBody>(context));
            await AnswerAsync(context, claimed ?? new { state = "pending" }, claimed is null ? 202 : 200);
        });

        Device("POST", "auth/logout", (context, access) =>
        {
            Api.Unlink(access, access.Device.Id);
            return NothingAsync(context);
        });
        Device("GET", "me", (context, access) => AnswerAsync(context, Api.Me(access)));
        Device("GET", "devices", (context, access) => AnswerAsync(context, Api.Devices(access)));
        Device("GET", "keys/me", (context, access) => AnswerAsync(context, Api.Key(access)));
        Device("GET", "events", EventsAsync);
        Device("GET", "sync/changes", (context, access) =>
            AnswerAsync(context, Api.Changes(access, Query(context, "since", 0L), Query(context, "limit", 500))));
        Device("POST", "attachments/{id}", async (context, access) =>
        {
            Api.PutAttachment(access, Id(context), context.Request.Headers["x-lintumi-epoch"], await BytesAsync(context, LargestAttachment));
            context.Response.StatusCode = 201;
        });
        Device("GET", "attachments/{id}", async (context, access) =>
        {
            var (epoch, body) = Api.Attachment(access, Id(context));
            context.Response.Headers["x-lintumi-epoch"] = epoch;
            context.Response.ContentType = "application/octet-stream";
            await context.Response.Body.WriteAsync(body, context.RequestAborted);
        });
        Device("POST", "commands", async (context, access) =>
        {
            var (command, isNew) = Api.CreateCommand(access, await ReadAsync<CommandBody>(context));
            await AnswerAsync(context, command, isNew ? 201 : 200);
        });
        Device("POST", "commands/{id}/cancel", (context, access) => AnswerAsync(context, Api.Cancel(access, Id(context))));

        Phone("DELETE", "me", async (context, access) =>
        {
            Api.DeleteAccount(access, (await ReadAsync<PasswordBody>(context)).Password);
            await NothingAsync(context);
        });
        Phone("DELETE", "devices/{id}", (context, access) =>
        {
            Api.Unlink(access, Id(context));
            return NothingAsync(context);
        });
        Phone("GET", "pairings/{id}", (context, access) => AnswerAsync(context, Api.Pairing(access, Id(context))));
        Phone("POST", "pairings/{id}/approve", async (context, access) =>
            await AnswerAsync(context, Api.Approve(access, Id(context), await ReadAsync<WrappedBundle>(context))));
        Phone("POST", "keys/rotate", async (context, access) =>
        {
            Api.Rotate(access, await ReadAsync<RotateBody>(context));
            await NothingAsync(context);
        });
        Phone("PUT", "sync/messages", async (context, access) => await AnswerAsync(context, Api.PutMessages(access, await ReadAsync<MessagesBody>(context))));
        Phone("PUT", "sync/sims", async (context, access) => await AnswerAsync(context, Api.PutSims(access, await ReadAsync<SimsBody>(context))));
        Phone("PUT", "sync/contacts", async (context, access) => await AnswerAsync(context, Api.PutContacts(access, await ReadAsync<ContactsBody>(context))));
        Phone("GET", "commands/pending", (context, access) => AnswerAsync(context, Api.Pending(access)));
        Phone("POST", "commands/{id}/state", async (context, access) =>
            await AnswerAsync(context, Api.Move(access, Id(context), await ReadAsync<StateBody>(context))));
    }

    private void Public(string method, string path, RequestDelegate handler) => _app.MapMethods("/api/v1/" + path, [method], handler);

    private void Device(string method, string path, Func<HttpContext, AccessState, Task> handler) =>
        Public(method, path, context => handler(context, Api.Authorize(context.Request.Headers.Authorization)));

    private void Phone(string method, string path, Func<HttpContext, AccessState, Task> handler) =>
        Public(method, path, context => handler(context, Api.Authorize(context.Request.Headers.Authorization, onlyPhone: true)));

    private async Task EventsAsync(HttpContext context, AccessState access)
    {
        var stream = Api.Listen(access);
        using var ping = new Timer(_ => stream.Ping(), null, PingEvery, PingEvery);
        try
        {
            context.Response.ContentType = "text/event-stream";
            context.Response.Headers.CacheControl = "no-store, no-transform";
            await foreach (var line in stream.Lines.ReadAllAsync(context.RequestAborted))
            {
                await context.Response.WriteAsync(line, context.RequestAborted);
                await context.Response.Body.FlushAsync(context.RequestAborted);
            }
        }
        finally
        {
            Api.Leave(access, stream);
        }
    }

    private async Task TestAsync(HttpContext context)
    {
        var line = Encoding.UTF8.GetString(await BytesAsync(context, LargestAttachment));
        string answer;
        try
        {
            answer = Controls is null ? throw new ArgumentException("There is no pretend phone.") : await Controls(line);
        }
        catch (Exception error) when (error is ArgumentException or ApiException)
        {
            context.Response.StatusCode = 400;
            answer = error.Message;
        }

        context.Response.ContentType = answer.StartsWith('{') || answer.StartsWith('[') ? "application/json; charset=utf-8" : "text/plain; charset=utf-8";
        await context.Response.WriteAsync(answer + "\n", context.RequestAborted);
    }
}

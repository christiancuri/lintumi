using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Lintumi.Core;
using Lintumi.Desktop.Localization;
using Lintumi.Desktop.Popup;
using Lintumi.Desktop.Settings;

namespace Lintumi.Desktop.Tests;

/// <summary>
/// The real model against a real API on this machine, with the pretend phone of the web app and invented data.
/// Runs only with <c>LINTUMI_TEST_API=http://localhost:3100</c> and <c>LINTUMI_TEST_PHONE</c>, the path of fake-phone.ts.
/// </summary>
public sealed class LiveTests
{
    private static readonly string? Phone = Environment.GetEnvironmentVariable("LINTUMI_TEST_PHONE");

    [LiveFact]
    public void Links_receives_replies_deletes_reconnects_and_unlinks() => UiThread.Run(async () =>
    {
        var folder = Directory.CreateTempSubdirectory("lintumi-live-").FullName;
        await using var phone = await PretendPhone.StartAsync(LiveFactAttribute.Server!);
        using var relay = new Relay(LiveFactAttribute.Server!);
        var accounts = new FakeAccounts();
        using var sessions = new SyncSessions(accounts, folder, _ => { });
        var preferences = new Preferences(new SettingsFile(null), new Strings(["en-US"], CultureInfo.GetCultureInfo("en-US")))
        {
            CustomServer = relay.Address,
        };
        var (popup, clipboard) = (new FakePopup(), new FakeClipboard());
        using var model = new AppModel(new AppServices(
            preferences, accounts, sessions, popup, new FakeNotifications(), clipboard, new FakeShell(), (_, _) => { }, TimeProvider.System));

        // Link.
        model.Start();
        model.IsMainOpen = true;
        await UiThread.UntilAsync(() => model.LinkState is LinkState.Code);
        await phone.SayAsync(((LinkState.Code)model.LinkState).Text);
        await UiThread.UntilAsync(() => model.Phase == AppPhase.Linked && model.Inbox.Conversations.Count > 3);

        // Receive, copy.
        await phone.SayAsync("text Your code: 333-444");
        await UiThread.UntilAsync(() => popup.Content is PopupContent.Code { Value: "333444" });
        popup.Action!();
        Assert.Equal(("333444", true), (clipboard.Text, clipboard.IsSecret));

        // Reply.
        var marina = model.Inbox.Conversations.First(conversation => conversation.Items.Any(item => item.Code == "333444"));
        model.Open(marina);
        model.SetDraft(marina, "On my way");
        await model.ReplyAsync(marina);
        await UiThread.UntilAsync(() => model.Current?.Last is { Body: "On my way", Delivery.State: DeliveryState.Delivered });

        // The server goes away and comes back.
        relay.Cut();
        await UiThread.UntilAsync(() => !model.IsConnected);
        await phone.SayAsync("text Still there?");
        relay.Restore();
        model.Wake();
        await UiThread.UntilAsync(() => model.IsConnected && model.Current?.Last?.Body == "Still there?");

        // Delete.
        var last = model.Current!.Last!.Id;
        await model.ConfirmAsync(new Confirmation.DeleteMessage(last));
        await UiThread.UntilAsync(() => model.Current is { } current && current.Items.All(item => item.Id != last));

        // Unlink.
        await model.ConfirmAsync(new Confirmation.Unlink());
        Assert.Equal(AppPhase.Unlinked, model.Phase);
        Assert.Null(accounts.Value);
        await model.StopAsync();
        Directory.Delete(folder, recursive: true);
    });

    /// <summary>fake-phone.ts, told what to do by its input. Its account goes away with it.</summary>
    private sealed class PretendPhone(Process process) : IAsyncDisposable
    {
        public static async Task<PretendPhone> StartAsync(Uri server)
        {
            var process = Process.Start(new ProcessStartInfo("node", [Phone!, "--api", server.GetLeftPart(UriPartial.Authority)])
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                WorkingDirectory = Path.GetDirectoryName(Phone)!,
            })!;
            var phone = new PretendPhone(process);
            await phone.UntilAsync("  deliver");
            return phone;
        }

        public async Task SayAsync(string line)
        {
            await process.StandardInput.WriteLineAsync(line);
            await UntilAsync("Done");
        }

        public async ValueTask DisposeAsync()
        {
            process.StandardInput.Close();
            await process.WaitForExitAsync();
            process.Dispose();
        }

        private async Task UntilAsync(string start)
        {
            while (await process.StandardOutput.ReadLineAsync() is { } line)
            {
                if (line.StartsWith(start, StringComparison.Ordinal))
                {
                    return;
                }
            }

            throw new InvalidOperationException("The pretend phone stopped.");
        }
    }

    /// <summary>Stands between the app and the server, so that the test can cut the line.</summary>
    private sealed class Relay : IDisposable
    {
        private readonly Uri _server;
        private readonly int _port;
        private readonly List<TcpClient> _open = [];
        private TcpListener _listener;

        public Relay(Uri server)
        {
            _server = server;
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            _port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _ = AcceptAsync(_listener);
        }

        public string Address => $"http://127.0.0.1:{_port}";

        public void Cut()
        {
            _listener.Dispose();
            lock (_open)
            {
                _open.ForEach(client => client.Dispose());
                _open.Clear();
            }
        }

        public void Restore()
        {
            _listener = new TcpListener(IPAddress.Loopback, _port);
            _listener.Start();
            _ = AcceptAsync(_listener);
        }

        public void Dispose() => Cut();

        private async Task AcceptAsync(TcpListener listener)
        {
            try
            {
                while (true)
                {
                    var (near, far) = (await listener.AcceptTcpClientAsync(), new TcpClient());
                    lock (_open)
                    {
                        _open.AddRange([near, far]);
                    }

                    await far.ConnectAsync(_server.Host, _server.Port);
                    _ = CopyAsync(near, far);
                    _ = CopyAsync(far, near);
                }
            }
            catch (Exception error) when (error is SocketException or ObjectDisposedException)
            {
                // Cut.
            }
        }

        private static async Task CopyAsync(TcpClient from, TcpClient to)
        {
            try
            {
                await from.GetStream().CopyToAsync(to.GetStream());
                to.Client.Shutdown(SocketShutdown.Send);
            }
            catch (Exception error) when (error is IOException or SocketException or ObjectDisposedException or InvalidOperationException)
            {
                // Cut.
            }
        }
    }

    [AttributeUsage(AttributeTargets.Method)]
    private sealed class LiveFactAttribute : FactAttribute
    {
        public LiveFactAttribute()
        {
            if (Server is null || Phone is null)
            {
                Skip = "Needs LINTUMI_TEST_API and LINTUMI_TEST_PHONE.";
            }
        }

        public static Uri? Server { get; } =
            Uri.TryCreate(Environment.GetEnvironmentVariable("LINTUMI_TEST_API"), UriKind.Absolute, out var server) && server.IsLoopback ? server : null;
    }
}

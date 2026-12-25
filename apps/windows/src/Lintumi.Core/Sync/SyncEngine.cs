using System.Text;
using System.Threading.Channels;

namespace Lintumi.Core;

/// <summary>
/// Keeps this PC in step with the account: listens for changes, reads them, and hands commands to the phone. Safe to use
/// from any thread: everything runs on its queue.
/// </summary>
public sealed partial class SyncEngine : IMessaging, IAsyncDisposable
{
    private static readonly TimeSpan CommandLife = TimeSpan.FromHours(24);

    private readonly SerialQueue _queue = new();
    private readonly Channel<SyncEvent> _events = Channel.CreateUnbounded<SyncEvent>();
    private readonly ApiClient _api;
    private readonly RecordStore _store;
    private readonly TimeProvider _time;
    private readonly Action<string> _log;
    private readonly Account _account;

    /// <summary>Ends what is not part of the connection, such as posting commands.</summary>
    private readonly CancellationTokenSource _life = new();

    // Decrypted, in memory only.
    private readonly Dictionary<string, PlainMessage> _messages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Person> _people = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PhoneLine> _lines = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PlainCommand> _commands = new(StringComparer.Ordinal);
    private Dictionary<string, RecordStore.LocalState> _states = new(StringComparer.Ordinal);
    private HashSet<string> _tombstones = new(StringComparer.Ordinal);

    private volatile Inbox _inbox = new();
    private volatile KeyRing _ring;
    private CancellationTokenSource? _connection;
    private CancellationTokenSource? _rest;
    private int _failures;

    /// <summary>The account is gone from this PC: nothing may be stored any more.</summary>
    private bool _hasEnded;

    /// <param name="directory">Where the encrypted records go; null keeps them in memory.</param>
    /// <param name="log">Gets ids, counts and types of errors, never what is in a text.</param>
    public SyncEngine(Account account, ApiClient api, string? directory, TimeProvider? time = null, Action<string>? log = null)
    {
        _account = account;
        _api = api;
        _time = time ?? TimeProvider.System;
        _log = log ?? (_ => { });
        _ring = new KeyRing(account.Bundle);
        _store = new RecordStore(directory, account.DeviceId);
    }

    /// <summary>For one reader. Completes when <see cref="RunAsync"/> returns.</summary>
    public IAsyncEnumerable<SyncEvent> Events => _events.Reader.ReadAllAsync();

    /// <summary>The newest one, at any time.</summary>
    public Inbox Inbox => _inbox;

    internal KeyRing Ring => _ring;

    /// <summary>Runs until it is cancelled or the session ends. Does not throw. Call it once.</summary>
    public Task RunAsync(CancellationToken cancellation = default) => _queue.RunAsync(async () =>
    {
        try
        {
            Reload();
            Publish();
        }
        catch (Exception error)
        {
            Log("cannot read the local records", error);
        }

        while (!cancellation.IsCancellationRequested && !_life.IsCancellationRequested)
        {
            using (_connection = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            {
                try
                {
                    await ListenAsync(_connection.Token);
                }
                catch (ApiException error) when (error.Error == ApiError.SessionEnded)
                {
                    if (!_hasEnded)
                    {
                        await WipeAsync();
                        Emit(new SyncEvent.Ended());
                    }
                }
                catch (Exception error)
                {
                    Log("connection lost", error);
                }
                finally
                {
                    _connection = null;
                }
            }

            if (_life.IsCancellationRequested)
            {
                break;
            }

            Emit(new SyncEvent.Connected(false));
            await RestAsync(cancellation);
        }

        _events.Writer.TryComplete();
    });

    /// <summary>The PC woke up or changed networks: do not wait for the old connection to time out.</summary>
    public void Reconnect() => _ = _queue.InvokeAsync(() =>
    {
        _failures = 0;
        _rest?.Cancel();
        _connection?.Cancel();
    });

    /// <summary>Unlinks this PC and forgets everything. Then <see cref="RunAsync"/> returns, without an <c>Ended</c>.</summary>
    public Task UnlinkAsync() => _queue.RunAsync(async () =>
    {
        if (_hasEnded)
        {
            return;
        }

        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await _api.SendAsync("POST", "auth/logout", cancellation: limit.Token);
        }
        catch (Exception error)
        {
            Log("the server was not told", error);
        }

        if (!_hasEnded)
        {
            await WipeAsync();
        }
    });

    /// <summary>Closes the files. The account stays: cancel <see cref="RunAsync"/> and wait for it first.</summary>
    public async ValueTask DisposeAsync()
    {
        await _queue.InvokeAsync(() =>
        {
            _life.Cancel();
            _rest?.Cancel();
            _connection?.Cancel();
            _store.Dispose();
        });
    }

    internal Task PullAsync() => _queue.RunAsync(() => PullOnQueueAsync(CancellationToken.None));

    private async Task RestAsync(CancellationToken cancellation)
    {
        if (cancellation.IsCancellationRequested)
        {
            return;
        }

        _failures++;
        var seconds = Math.Min(60, Math.Pow(2, Math.Min(_failures, 7) - 1)) * (0.8 + (Random.Shared.NextDouble() * 0.4));
        using (_rest = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(seconds), _time, _rest.Token);
            }
            catch (OperationCanceledException)
            {
                // Try now, or leave.
            }
            finally
            {
                _rest = null;
            }
        }
    }

    private async Task WipeAsync()
    {
        // First: whatever still comes back from the network finds it and stores nothing.
        _hasEnded = true;
        _life.Cancel();
        _rest?.Cancel();
        _connection?.Cancel();
        _messages.Clear();
        _people.Clear();
        _lines.Clear();
        _commands.Clear();
        _inbox = new();
        try
        {
            await _api.ForgetAsync();
        }
        catch (Exception error)
        {
            Log("could not remove the account", error);
        }

        try
        {
            _store.Remove();
        }
        catch (Exception error)
        {
            Log("could not remove the local data", error);
        }
    }

    private async Task ListenAsync(CancellationToken cancellation)
    {
        await using var live = await _api.EventsAsync(cancellation);
        _failures = 0;
        Emit(new SyncEvent.Connected(true));
        await CheckEpochAsync(cancellation);
        KickFlush();
        var parser = new EventParser();
        await foreach (var chunk in live.ReadAsync(cancellation))
        {
            foreach (var found in parser.Push(chunk))
            {
                await HandleAsync(found, cancellation);
            }
        }
    }

    private async Task HandleAsync(ServerEvent found, CancellationToken cancellation)
    {
        var data = Encoding.UTF8.GetBytes(found.Data);
        switch (found.Name)
        {
            case "phone":
                Emit(new SyncEvent.PhoneChanged(CoreJson.Decode<PhoneStatus>(data)));
                break;
            case "change":
                // An event can be older than what was read already. The very first read always happens.
                if (CoreJson.Decode<ChangeEvent>(data).Seq > _store.Seq || !_store.HasHistory)
                {
                    await PullOnQueueAsync(cancellation);
                }

                Emit(new SyncEvent.Synced(_time.GetUtcNow()));
                break;
        }
    }

    private void Publish()
    {
        _inbox = Inbox.Build(
            _messages.Values,
            _people.Values,
            [.. _commands.Values.OrderBy(plain => plain.Command.CreatedAt)],
            _states.ToDictionary(pair => pair.Key, pair => pair.Value.ReadUpTo, StringComparer.Ordinal),
            _states.Where(pair => pair.Value.ArchivedAt is not null)
                .ToDictionary(pair => pair.Key, pair => pair.Value.ArchivedAt!.Value, StringComparer.Ordinal),
            _tombstones,
            _time.GetUtcNow(),
            _lines.Values);
        Emit(new SyncEvent.InboxChanged(_inbox));
    }

    private void Emit(SyncEvent found) => _events.Writer.TryWrite(found);

    private void Log(string what, Exception error) => _log(error is ApiException api ? $"{what}: {api.Message}" : $"{what}: {error.GetType().Name}");

    private sealed record ChangeEvent(long Seq);
}

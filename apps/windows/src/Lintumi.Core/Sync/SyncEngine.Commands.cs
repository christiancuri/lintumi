using System.Globalization;

namespace Lintumi.Core;

public sealed partial class SyncEngine
{
    private static readonly TimeSpan FlushRetry = TimeSpan.FromSeconds(10);

    /// <summary>Commands that were never on their way to the server, so they can be taken back without asking it.</summary>
    private readonly HashSet<string> _neverPosted = new(StringComparer.Ordinal);
    private bool _isFlushing;

    /// <summary>For tests: a flush is going on, or commands are held.</summary>
    internal bool IsFlushing
    {
        get => Volatile.Read(ref _isFlushing);
        set => Volatile.Write(ref _isFlushing, value);
    }

    public Task<string> SendAsync(IReadOnlyList<string> addresses, string body, int? sim, string? simId = null) =>
        OnQueue(() => Enqueue(CommandType.Send, new SendPayload(addresses.ToValueList(), body, sim, simId)));

    public Task MarkReadAsync(string conversationId) => OnQueue(() =>
    {
        var unread = _inbox.Conversation(conversationId)?.Items.Where(item => item.IsUnread).ToList();
        if (unread is not { Count: > 0 })
        {
            return;
        }

        var upTo = unread.Max(item => item.Date.ToUnixTimeMilliseconds());
        UpdateState(conversationId, state => state with { ReadUpTo = Math.Max(state.ReadUpTo, upTo) });
        Enqueue(CommandType.MarkRead, new MarkReadPayload(conversationId, upTo));
    });

    public Task DeleteConversationAsync(string conversationId) => OnQueue(() =>
    {
        if (_inbox.Conversation(conversationId) is not { } conversation)
        {
            return;
        }

        // Texts that never became messages exist only as commands.
        foreach (var item in conversation.Items)
        {
            if (item is { CommandId: { } command, Delivery.NeedsAttention: true })
            {
                Forget(command);
            }
        }

        if (conversation.Items.Any(item => item.CommandId is null))
        {
            Enqueue(CommandType.Delete, new DeletePayload { ConversationId = conversationId });
        }
        else
        {
            Publish();
        }
    });

    public Task DeleteMessageAsync(string messageId) =>
        OnQueue(() => { Enqueue(CommandType.Delete, new DeletePayload { MessageIds = [messageId] }); });

    public Task SetArchivedAsync(bool archived, string conversationId) => OnQueue(() =>
    {
        var last = _inbox.Conversation(conversationId)?.Last?.Date.ToUnixTimeMilliseconds();
        UpdateState(conversationId, state => state with { ArchivedAt = archived ? last : null });
        Publish();
    });

    public Task DismissAsync(string commandId) => OnQueue(() =>
    {
        Forget(commandId);
        Publish();
    });

    public Task CancelAsync(string commandId) => _queue.RunAsync(async () =>
    {
        ThrowIfEnded();
        if (!_commands.TryGetValue(commandId, out var plain) || plain.Command.State != CommandState.Queued)
        {
            return;
        }

        var cancelled = plain.Command with { State = CommandState.Failed, ErrorCode = "cancelled" };
        if (!_neverPosted.Remove(commandId))
        {
            try
            {
                cancelled = await _api.CallAsync<Command>("POST", $"commands/{commandId}/cancel", cancellation: _life.Token);
            }
            catch (ApiException error) when (error.Status == 404)
            {
                // The server never got it.
            }

            ThrowIfEnded();
        }

        _store.Put(cancelled, isLocal: false);
        ReloadCommand(commandId);
        Publish();
    });

    public Task<byte[]> AttachmentAsync(string attachmentId) => _queue.RunAsync(async () =>
    {
        ThrowIfEnded();
        var response = await _api.SendAsync("GET", "attachments/" + Uri.EscapeDataString(attachmentId), cancellation: _life.Token);
        return int.TryParse(response.Epoch, NumberStyles.None, CultureInfo.InvariantCulture, out var epoch)
            ? _ring.OpenAttachment(response.Body, attachmentId, epoch)
            : throw ApiException.BadResponse();
    });

    internal Task FlushAsync() => _queue.RunAsync(FlushOnQueueAsync);

    private Task OnQueue(Action work) => _queue.InvokeAsync(() =>
    {
        ThrowIfEnded();
        work();
    });

    private Task<T> OnQueue<T>(Func<T> work) => _queue.InvokeAsync(() =>
    {
        ThrowIfEnded();
        return work();
    });

    private void ThrowIfEnded()
    {
        if (_hasEnded)
        {
            throw ApiException.SessionEnded();
        }
    }

    private void UpdateState(string conversationId, Func<RecordStore.LocalState, RecordStore.LocalState> change)
    {
        var state = change(_states.GetValueOrDefault(conversationId) ?? new());
        _store.Put(state, conversationId);
        _states[conversationId] = state;
    }

    /// <summary>Stored before it is posted: a crash or no network loses nothing, and the same id is never done twice.</summary>
    private string Enqueue<T>(CommandType type, T payload)
    {
        // Lower case: the id is part of what the envelope authenticates.
        var id = Guid.NewGuid().ToString("D");
        var created = _time.GetUtcNow();
        var expiresAt = (created + CommandLife).ToUnixTimeMilliseconds();
        var command = new Command
        {
            Id = id,
            Type = type,
            Payload = _ring.Seal(CoreJson.Encode(payload), EnvelopeKind.Command(type, expiresAt), id),
            State = CommandState.Queued,
            CreatedAt = created.ToUnixTimeMilliseconds(),
            ExpiresAt = expiresAt,
            DeviceId = _account.DeviceId,
            Seq = 0,
        };
        _store.Put(command, isLocal: true);
        _neverPosted.Add(id);
        ReloadCommand(id);
        Publish();
        KickFlush();
        return id;
    }

    // Handing over

    private void KickFlush() => _ = FlushAsync();

    /// <summary>
    /// Posts what the server does not have, oldest first. Stops at the first sign of trouble with the network. Does not throw.
    /// </summary>
    private async Task FlushOnQueueAsync()
    {
        if (_isFlushing || _hasEnded || _life.IsCancellationRequested)
        {
            return;
        }

        _isFlushing = true;
        try
        {
            while (_store.Commands().Find(stored => stored is { IsLocal: true, Command.State: CommandState.Queued }) is { } next)
            {
                await PostAsync(next.Command);
                Publish();
            }
        }
        catch (ApiException error) when (error.Status == 429 || error.Status >= 500)
        {
            Log("commands wait for the server", error);
            _ = FlushLaterAsync();
        }
        catch (Exception error)
        {
            Log("commands wait for the connection", error);
        }
        finally
        {
            _isFlushing = false;
        }
    }

    private async Task FlushLaterAsync()
    {
        try
        {
            await Task.Delay(FlushRetry, _time, _life.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await FlushOnQueueAsync();
    }

    private async Task PostAsync(Command command)
    {
        _neverPosted.Remove(command.Id);
        if (command.ExpiresAt <= _time.GetUtcNow().ToUnixTimeMilliseconds())
        {
            command = command with { State = CommandState.Expired };
        }
        else
        {
            try
            {
                command = await _api.CallAsync<Command>(
                    "POST", "commands", new { command.Id, command.Type, command.Payload, command.ExpiresAt }, cancellation: _life.Token);
            }
            catch (ApiException error) when (error.Status is >= 400 and < 500 and not (401 or 408 or 429))
            {
                command = command with { State = CommandState.Failed, ErrorCode = error.Code };
            }

            _life.Token.ThrowIfCancellationRequested();
        }

        _store.Put(command, isLocal: false);
        ReloadCommand(command.Id);
    }
}

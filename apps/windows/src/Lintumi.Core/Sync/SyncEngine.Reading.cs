using System.Text.Json;

namespace Lintumi.Core;

public sealed partial class SyncEngine
{
    private async Task PullOnQueueAsync(CancellationToken cancellation)
    {
        var isHistory = !_store.HasHistory;
        var askedForKeys = false;
        var (fresh, late) = (new List<string>(), new List<string>());
        for (var hasMore = true; hasMore;)
        {
            var since = _store.Seq;
            var page = await _api.CallAsync<Changes>(
                "GET", FormattableString.Invariant($"sync/changes?since={since}&limit=500"), cancellation: cancellation);
            if (page.HasMore && page.Seq <= since)
            {
                throw ApiException.BadResponse();
            }

            if (!askedForKeys && NeedsKeys(page))
            {
                askedForKeys = true;
                await FetchKeysAsync(cancellation);
            }

            // The account may have been wiped while waiting.
            cancellation.ThrowIfCancellationRequested();
            Apply(page, isHistory, fresh, late);
            hasMore = page.HasMore;
            if (hasMore)
            {
                Publish();
            }
        }

        if (isHistory)
        {
            _store.SetHasHistory(_time.GetUtcNow().ToUnixTimeMilliseconds());
        }

        Publish();
        Announce(fresh);
        AnnounceMissed(late);
    }

    private void Announce(List<string> fresh)
    {
        foreach (var id in fresh)
        {
            if (!_messages.TryGetValue(id, out var plain) || _inbox.Conversation(plain.Message.ConversationId) is not { } conversation
                || conversation.Items.FirstOrDefault(item => item.Id == id) is not { } item)
            {
                continue;
            }

            var sender = conversation.IsGroup && item.From is { } from ? _inbox.NameOf(from) ?? Addresses.Format(from) : conversation.Title;
            Emit(new SyncEvent.Arrived(item, sender));
        }
    }

    private void AnnounceMissed(List<string> late)
    {
        if (late.Count == 0)
        {
            return;
        }

        // Some may have been read or deleted by a later page.
        var missed = late.ToHashSet(StringComparer.Ordinal);
        var ids = _inbox.Conversations.SelectMany(conversation => conversation.Items)
            .Where(item => item.IsUnread && missed.Contains(item.Id)).Select(item => item.Id).ToValueList();
        if (ids.Count > 0)
        {
            Emit(new SyncEvent.Missed(ids));
        }
    }

    /// <summary>Stores a page, all or nothing with its reading position.</summary>
    /// <param name="fresh">Gets the texts worth a pop-up.</param>
    /// <param name="late">Gets those that came while this PC was away.</param>
    private void Apply(Changes page, bool isHistory, List<string> fresh, List<string> late)
    {
        Save(page);
        var (now, historyEnd) = (_time.GetUtcNow(), UnixTime.FromMilliseconds(_store.HistoryEnd));
        foreach (var (id, message) in page.Messages)
        {
            if (message is null)
            {
                // The text it was sent from must not come back in its place.
                if (_messages.TryGetValue(id, out var old) && old.Payload.CommandId is { } command)
                {
                    Forget(command);
                }

                _messages.Remove(id);
                _tombstones.Add(id);
                continue;
            }

            var isKnown = _messages.ContainsKey(id);
            if (PopupRule.IsFresh(message, isKnown, isHistory, now))
            {
                fresh.Add(id);
            }
            else if (PopupRule.IsLate(message, isKnown, isHistory, now, historyEnd))
            {
                late.Add(id);
            }

            Set(_messages, id, Open(message));
            _tombstones.Remove(id);
        }

        foreach (var (id, contact) in page.Contacts)
        {
            Set(_people, id, contact is null ? null : Open(contact));
        }

        foreach (var (id, sim) in page.Sims)
        {
            Set(_lines, id, sim is null ? null : Open(sim));
        }

        foreach (var command in page.Commands)
        {
            ReloadCommand(command.Id);
        }
    }

    private void Save(Changes page) => _store.Transaction(() =>
    {
        foreach (var (id, message) in page.Messages)
        {
            if (message is null)
            {
                _store.DeleteMessage(id);
            }
            else
            {
                _store.Put(message);
            }
        }

        foreach (var (id, contact) in page.Contacts)
        {
            if (contact is null)
            {
                _store.DeleteContact(id);
            }
            else
            {
                _store.Put(contact);
            }
        }

        foreach (var (id, sim) in page.Sims)
        {
            if (sim is null)
            {
                _store.DeleteSim(id);
            }
            else
            {
                _store.Put(sim);
            }
        }

        foreach (var command in page.Commands)
        {
            _store.Put(command, isLocal: false);
        }

        _store.Seq = page.Seq;
    });

    // Decryption

    /// <summary>Reads and opens everything again: at launch, and when a new key arrives.</summary>
    private void Reload()
    {
        _messages.Clear();
        foreach (var message in _store.Messages())
        {
            Set(_messages, message.Id, Open(message));
        }

        _people.Clear();
        foreach (var contact in _store.Contacts())
        {
            Set(_people, contact.Id, Open(contact));
        }

        _lines.Clear();
        foreach (var sim in _store.Sims())
        {
            Set(_lines, sim.Id, Open(sim));
        }

        _commands.Clear();
        foreach (var stored in _store.Commands())
        {
            Set(_commands, stored.Command.Id, Open(stored));
        }

        _states = _store.LocalStates();
        _tombstones = new(_store.Tombstones(), StringComparer.Ordinal);
    }

    private void ReloadCommand(string id) => Set(_commands, id, _store.Commands(id) is [var stored] ? Open(stored) : null);

    private void Forget(string command)
    {
        _store.DismissCommand(command);
        _commands.Remove(command);
    }

    private PlainMessage? Open(Message message) =>
        Open<MessagePayload>(message.Payload, EnvelopeKind.Message, message.Id) is { } payload ? new(message, payload) : null;

    private Person? Open(Contact contact) =>
        Open<ContactPayload>(contact.Payload, EnvelopeKind.Contact, contact.Id) is { } payload ? new(payload.Name, payload.Address) : null;

    private PhoneLine? Open(SimRecord sim) =>
        Open<SimPayload>(sim.Payload, EnvelopeKind.Sim, sim.Id) is { } payload
            ? new(sim.Id, payload.Slot, payload.Label, payload.Carrier, payload.Number, payload.Color)
            : null;

    private PlainCommand? Open(RecordStore.StoredCommand stored)
    {
        if (stored.IsDismissed)
        {
            return null;
        }

        var command = stored.Command;
        var plain = new PlainCommand(command, stored.IsLocal);
        var kind = EnvelopeKind.Command(command.Type, command.ExpiresAt);
        return command.Type switch
        {
            CommandType.Send => Open<SendPayload>(command.Payload, kind, command.Id) is { } send ? plain with { Send = send } : null,
            CommandType.Delete => Open<DeletePayload>(command.Payload, kind, command.Id) is { } delete ? plain with { Delete = delete } : null,
            _ => plain,
        };
    }

    private T? Open<T>(string envelope, EnvelopeKind kind, string id)
        where T : class
    {
        try
        {
            return CoreJson.Decode<T>(_ring.Open(envelope, kind, id));
        }
        catch (Exception error) when (error is CryptoException or JsonException)
        {
            Log("cannot open " + id, error);
            return null;
        }
    }

    private static void Set<T>(Dictionary<string, T> values, string id, T? value)
        where T : class
    {
        if (value is null)
        {
            values.Remove(id);
        }
        else
        {
            values[id] = value;
        }
    }

    // Keys

    private bool NeedsKeys(Changes page) =>
        page.Commands.Select(command => command.Payload)
            .Concat(page.Messages.Select(change => change.Record?.Payload))
            .Concat(page.Contacts.Select(change => change.Record?.Payload))
            .Concat(page.Sims.Select(change => change.Record?.Payload))
            .Any(envelope => envelope?.Split('.') is [_, var epoch, _, _] && !_ring.Bundle.Keys.ContainsKey(epoch));

    /// <summary>
    /// After an unlink the phone changes the key. New texts must not use the old one, which the unlinked device has.
    /// </summary>
    private async Task CheckEpochAsync(CancellationToken cancellation)
    {
        var answer = await _api.CallAsync<DevicesResponse>("GET", "devices", cancellation: cancellation);
        if (answer.Epoch > _ring.Bundle.Epoch)
        {
            await FetchKeysAsync(cancellation);
        }
    }

    private async Task FetchKeysAsync(CancellationToken cancellation)
    {
        DeviceKey key;
        try
        {
            key = await _api.CallAsync<DeviceKey>("GET", "keys/me", cancellation: cancellation);
        }
        catch (ApiException error) when (error.Status == 404)
        {
            Log("no key for this PC yet", error);
            return;
        }

        if (key.Epoch <= _ring.Bundle.Epoch)
        {
            return;
        }

        KeyRing next;
        try
        {
            next = OpenKey(key);
        }
        catch (CryptoException error)
        {
            Log($"the new key was refused, {error.Error}", error);
            Emit(new SyncEvent.KeyRefused(true));
            return;
        }

        await _api.UpdateAsync(next.Bundle);
        ThrowIfEnded();
        _ring = next;
        Emit(new SyncEvent.KeyRefused(false));
        Reload();
    }

    /// <summary>Throws for a bundle that cannot be opened, or that may not be the phone's.</summary>
    private KeyRing OpenKey(DeviceKey key)
    {
        using var device = _account.OpenDeviceKey();
        var bundle = Wrap.Open(new WrappedBundle(key.PublicKey, key.Wrapped), device, WrapContext.Rotate(_account.DeviceId, key.Epoch));
        return bundle.Epoch == key.Epoch && bundle.Continues(_ring.Bundle)
            ? new KeyRing(bundle)
            : throw new CryptoException(CryptoError.UntrustedBundle);
    }
}

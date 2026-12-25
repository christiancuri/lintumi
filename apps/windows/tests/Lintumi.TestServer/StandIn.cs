using System.Text.RegularExpressions;
using Lintumi.Core;

namespace Lintumi.TestServer;

/// <summary>
/// The rules of docs/api.md, in memory: what the Windows app and a phone use of them. It has no Google sign-in, push, rate
/// limits or <c>/sync/reset</c>. The scenarios of Lintumi.Core.Tests run against it and against the real API.
/// </summary>
internal sealed partial class StandIn
{
    private const long LostAnswerAfter = 10_000;
    private const long RefreshGrace = 30_000;
    private const long LongestCommand = (24 * 60 + 5) * 60 * 1000;
    private const int MostStreams = 5;
    private const int MostDevices = 20;
    private const int LargestEnvelope = 64 * 1024;
    private const int LargestContact = 8 * 1024;

    private readonly Lock _lock = new();
    private readonly List<AccountState> _accounts = [];
    private readonly Dictionary<string, PairingState> _pairings = new(StringComparer.Ordinal);
    private readonly Dictionary<string, AccessState> _access = new(StringComparer.Ordinal);
    private readonly Dictionary<string, RefreshState> _refresh = new(StringComparer.Ordinal);

    // Sessions

    public object Register(RegisterBody body)
    {
        Check(body.Device.Kind == "android" && body.Email.Contains('@', StringComparison.Ordinal) && body.Password.Length is >= 8 and <= 256);
        lock (_lock)
        {
            var email = body.Email.Trim().ToLowerInvariant();
            if (_accounts.Exists(account => account.Email == email))
            {
                throw new Refusal(409, "email_taken");
            }

            var account = new AccountState { Email = email, Password = body.Password };
            var device = new DeviceState { Kind = body.Device.Kind, Name = Name(body.Device.Name) };
            account.Devices.Add(device);
            _accounts.Add(account);
            return Issue(account, device);
        }
    }

    public object Refresh(RefreshBody body)
    {
        lock (_lock)
        {
            if (!_refresh.TryGetValue(body.RefreshToken, out var token) || !token.Account.Devices.Contains(token.Device))
            {
                throw new Refusal(401, "invalid_refresh_token");
            }

            var age = Clock.Now() - (token.RotatedAt ?? 0);
            var isUnused = token.Successor is not null && token.Successor == token.Device.UnusedSession;
            if (token.IsReplaced || (token.RotatedAt is not null && !isUnused && age > RefreshGrace))
            {
                Revoke(token.Account, token.Device);
                throw new Refusal(401, "invalid_refresh_token");
            }

            if (token.RotatedAt is not null && (!isUnused || age <= LostAnswerAfter))
            {
                throw new Refusal(409, "refresh_conflict");
            }

            if (token.Successor is { } lost)
            {
                _refresh[lost].IsReplaced = true;
            }

            var session = Issue(token.Account, token.Device);
            token.RotatedAt = Clock.Now();
            token.Successor = token.Device.UnusedSession;
            return session;
        }
    }

    /// <summary>Whose request this is.</summary>
    public AccessState Authorize(string? header, bool onlyPhone = false)
    {
        lock (_lock)
        {
            if (header?.StartsWith("Bearer ", StringComparison.Ordinal) != true || !_access.TryGetValue(header["Bearer ".Length..], out var access))
            {
                throw new Refusal(401, "unauthorized");
            }

            if (access.IsExpired)
            {
                throw new Refusal(401, "token_expired");
            }

            var device = access.Device;
            if (!_accounts.Contains(access.Account) || !access.Account.Devices.Contains(device))
            {
                throw new Refusal(401, "session_revoked");
            }

            if (device.UnusedSession == access.SessionId)
            {
                device.UnusedSession = null;
            }

            device.LastSeenAt = Clock.Now();
            return onlyPhone && !device.IsPhone ? throw new Refusal(403, "forbidden") : access;
        }
    }

    public bool IsPhone(string? header)
    {
        lock (_lock)
        {
            return header?.StartsWith("Bearer ", StringComparison.Ordinal) == true
                && _access.TryGetValue(header["Bearer ".Length..], out var access) && access.Device.IsPhone;
        }
    }

    public object Me(AccessState access)
    {
        lock (_lock)
        {
            return new { user = UserOf(access.Account), device = DeviceOf(access.Device, access.Device) };
        }
    }

    public void DeleteAccount(AccessState access, string? password)
    {
        lock (_lock)
        {
            if (password != access.Account.Password)
            {
                throw new Refusal(403, "invalid_password");
            }

            _accounts.Remove(access.Account);
            foreach (var device in access.Account.Devices.ToList())
            {
                Revoke(access.Account, device);
            }
        }
    }

    // Devices, linking, keys

    public object Devices(AccessState access)
    {
        lock (_lock)
        {
            var devices = access.Account.Devices.Where(device => device.IsPhone || access.Account.Linked.Contains(device));
            return new { devices = devices.Select(device => DeviceOf(device, access.Device)).ToArray(), access.Account.Epoch };
        }
    }

    public void Unlink(AccessState access, string deviceId)
    {
        lock (_lock)
        {
            Revoke(access.Account, access.Account.Devices.Find(device => device.Id == deviceId) ?? throw new Refusal(404, "device_not_found"));
        }
    }

    public object CreatePairing(PairingBody body)
    {
        Check(body.Kind is "web" or "macos" or "windows" && IsPublicKey(body.PublicKey));
        var pairing = new PairingState { PublicKey = body.PublicKey, Kind = body.Kind, Name = Name(body.Name) };
        lock (_lock)
        {
            _pairings[pairing.Id] = pairing;
        }

        return new { pairing.Id, pairing.PollToken, pairing.ExpiresAt };
    }

    public object Pairing(AccessState access, string id)
    {
        lock (_lock)
        {
            var pairing = Find(id);
            return pairing.Account is null || pairing.Account == access.Account
                ? new { pairing.Id, pairing.Kind, pairing.Name, pairing.PublicKey, pairing.ExpiresAt }
                : throw new Refusal(404, "pairing_not_found");
        }
    }

    public object Approve(AccessState access, string id, WrappedBundle answer)
    {
        Check(IsPublicKey(answer.PublicKey) && WrappedText().IsMatch(answer.Wrapped));
        lock (_lock)
        {
            var pairing = Find(id);
            if (pairing.Account is not null)
            {
                throw pairing.Account == access.Account ? new Refusal(409, "pairing_used") : new Refusal(404, "pairing_not_found");
            }

            if (access.Account.Linked.Count() >= MostDevices)
            {
                throw new Refusal(409, "device_limit");
            }

            pairing.Account = access.Account;
            pairing.Answer = answer;
            pairing.Device = new() { Kind = pairing.Kind, Name = pairing.Name, PublicKey = pairing.PublicKey, UnclaimedUntil = pairing.ExpiresAt };
            access.Account.Devices.Add(pairing.Device);
            return new { device = DeviceOf(pairing.Device, access.Device) };
        }
    }

    /// <summary>Null while the phone has not approved it.</summary>
    public object? Claim(string id, ClaimBody body)
    {
        lock (_lock)
        {
            var pairing = Find(id);
            if (pairing.PollToken != body.PollToken)
            {
                throw new Refusal(404, "pairing_not_found");
            }

            if (pairing is not { Account: { } account, Device: { } device, Answer: { } answer })
            {
                return null;
            }

            if (pairing.IsClaimed)
            {
                throw new Refusal(409, "pairing_used");
            }

            pairing.IsClaimed = true;
            if (!account.Devices.Contains(device))
            {
                throw new Refusal(404, "pairing_not_found");
            }

            device.UnclaimedUntil = null;
            return new { session = Issue(account, device), answer.PublicKey, answer.Wrapped };
        }
    }

    public void Rotate(AccessState access, RotateBody body)
    {
        Check(body.Entries.All(entry => IsPublicKey(entry.PublicKey) && WrappedText().IsMatch(entry.Wrapped)));
        lock (_lock)
        {
            var account = access.Account;
            var linked = account.Linked.ToDictionary(device => device.Id, StringComparer.Ordinal);
            if (body.Entries.Any(entry => !linked.ContainsKey(entry.DeviceId)))
            {
                throw new Refusal(404, "device_not_found");
            }

            if (body.Entries.Count != linked.Count)
            {
                throw new Refusal(409, "entries_mismatch");
            }

            if (body.Epoch > 1 && body.Epoch == account.Epoch
                && body.Entries.All(entry => linked[entry.DeviceId].Key is { } key && key.Epoch == body.Epoch && key.Wrapped == entry.Wrapped))
            {
                return;
            }

            if (body.Epoch != account.Epoch + 1)
            {
                throw new Refusal(409, "epoch_conflict");
            }

            foreach (var entry in body.Entries)
            {
                linked[entry.DeviceId].Key = new(body.Epoch, entry.PublicKey, entry.Wrapped);
            }

            account.Epoch = body.Epoch;
        }
    }

    public DeviceKey Key(AccessState access)
    {
        lock (_lock)
        {
            return access.Device.Key ?? throw new Refusal(404, "no_key");
        }
    }

    // Sync

    public object PutMessages(AccessState access, MessagesBody body)
    {
        Check(body.Messages.Count <= 200 && body.Deleted.Count <= 200 && body.Deleted.All(IsId));
        Check(body.Messages.All(message => IsId(message.Id) && IsId(message.ConversationId) && IsEnvelope(message.Payload, LargestEnvelope)));
        return Put(access.Account, access.Account.Messages, body.Messages.Select(message => (message.Id, message with { Seq = 0 })), body.Deleted);
    }

    public object PutContacts(AccessState access, ContactsBody body)
    {
        Check(body.Contacts.Count <= 500 && body.Deleted.Count <= 500 && body.Deleted.All(IsId));
        Check(body.Contacts.All(contact => IsId(contact.Id) && IsEnvelope(contact.Payload, LargestContact)));
        return Put(access.Account, access.Account.Contacts, body.Contacts.Select(contact => (contact.Id, contact with { Seq = 0 })), body.Deleted);
    }

    public object PutSims(AccessState access, SimsBody body)
    {
        Check(body.Sims.Count <= 50 && body.Deleted.Count <= 50 && body.Deleted.All(IsId));
        Check(body.Sims.All(sim => IsId(sim.Id) && IsEnvelope(sim.Payload, LargestContact)));
        return Put(access.Account, access.Account.Sims, body.Sims.Select(sim => (sim.Id, sim with { Seq = 0 })), body.Deleted);
    }

    public object Changes(AccessState access, long since, int limit)
    {
        Check(since >= 0 && limit is >= 1 and <= 500);
        lock (_lock)
        {
            var account = access.Account;
            var all = account.Messages.Select(pair => (pair.Value.Seq, List: "messages", Record: Record(pair.Key, pair.Value, message => message with { Seq = pair.Value.Seq })))
                .Concat(account.Contacts.Select(pair => (pair.Value.Seq, List: "contacts", Record: Record(pair.Key, pair.Value, contact => contact with { Seq = pair.Value.Seq }))))
                .Concat(account.Sims.Select(pair => (pair.Value.Seq, List: "sims", Record: Record(pair.Key, pair.Value, sim => sim with { Seq = pair.Value.Seq }))))
                .Concat(account.Commands.Select(command => (command.Seq, List: "commands", Record: (object)command)))
                .Where(change => change.Seq > since).OrderBy(change => change.Seq).ToList();
            var page = all.Take(limit).ToList();
            object[] Of(string list) => [.. page.Where(change => change.List == list).Select(change => change.Record)];
            var hasMore = all.Count > limit;
            return new
            {
                messages = Of("messages"),
                contacts = Of("contacts"),
                sims = Of("sims"),
                commands = Of("commands"),
                seq = hasMore ? page[^1].Seq : account.Seq,
                hasMore,
            };
        }
    }

    public void PutAttachment(AccessState access, string id, string? epoch, byte[] body)
    {
        Check(IsId(id) && KeyRing.ParseEpoch(epoch ?? "") is not null && body.Length >= Gcm.NonceSize + Gcm.TagSize);
        lock (_lock)
        {
            access.Account.Attachments[id] = (epoch!, body);
        }
    }

    public (string Epoch, byte[] Body) Attachment(AccessState access, string id)
    {
        lock (_lock)
        {
            return access.Account.Attachments.TryGetValue(id, out var found) ? found : throw new Refusal(404, "attachment_not_found");
        }
    }

    // Commands

    public (Command Command, bool IsNew) CreateCommand(AccessState access, CommandBody body)
    {
        Check(CommandId().IsMatch(body.Id) && IsEnvelope(body.Payload, LargestEnvelope));
        lock (_lock)
        {
            if (access.Account.Commands.Find(command => command.Id == body.Id) is { } known)
            {
                return known.Type == body.Type && known.Payload == body.Payload && known.ExpiresAt == body.ExpiresAt
                    ? (known, false)
                    : throw new Refusal(409, "command_conflict");
            }

            var now = Clock.Now();
            if (body.ExpiresAt <= now || body.ExpiresAt > now + LongestCommand)
            {
                throw new Refusal(400, "invalid_expiry");
            }

            var made = new Command
            {
                Id = body.Id,
                Type = body.Type,
                Payload = body.Payload,
                State = CommandState.Queued,
                CreatedAt = now,
                ExpiresAt = body.ExpiresAt,
                DeviceId = access.Device.Id,
                Seq = ++access.Account.Seq,
            };
            access.Account.Commands.Add(made);
            Changed(access.Account);
            return (made, true);
        }
    }

    public object Pending(AccessState access)
    {
        lock (_lock)
        {
            return new
            {
                commands = access.Account.Commands
                    .Where(command => command.State == CommandState.Accepted || (command.State == CommandState.Queued && command.ExpiresAt > Clock.Now()))
                    .Take(500).ToArray(),
            };
        }
    }

    public Command Move(AccessState access, string id, StateBody body)
    {
        Check(body.State != CommandState.Queued && (body.ErrorCode is null || ErrorText().IsMatch(body.ErrorCode)) && (body.MessageId is null || IsId(body.MessageId)));
        return Step(access.Account, id, command =>
            command.State == body.State ? command
            : CanMove(command.Type, command.State, body.State)
                ? command with { State = body.State, ErrorCode = body.ErrorCode ?? command.ErrorCode, MessageId = body.MessageId ?? command.MessageId }
                : null);
    }

    public Command Cancel(AccessState access, string id) => Step(access.Account, id, command => command switch
    {
        { State: CommandState.Failed, ErrorCode: "cancelled" } => command,
        { State: CommandState.Queued } => command with { State = CommandState.Failed, ErrorCode = "cancelled" },
        _ => null,
    });

    // Events

    public EventStream Listen(AccessState access)
    {
        var stream = new EventStream();
        lock (_lock)
        {
            var (account, device) = (access.Account, access.Device);
            device.Streams.Add(stream);
            if (device.Streams.Count > MostStreams)
            {
                device.Streams[0].End();
            }

            if (device.IsPhone)
            {
                PhoneSeen(account, except: stream);
            }

            stream.Send("phone", PhoneOf(account));
            stream.Send("change", new { account.Seq });
        }

        return stream;
    }

    public void Leave(AccessState access, EventStream stream)
    {
        lock (_lock)
        {
            stream.End();
            if (access.Device.Streams.Remove(stream) && access.Device.IsPhone)
            {
                PhoneSeen(access.Account);
            }
        }
    }

    // What only a test can do

    /// <summary>Every linked device has to refresh its session.</summary>
    public void ExpireAccess()
    {
        lock (_lock)
        {
            foreach (var access in _access.Values.Where(access => !access.Device.IsPhone))
            {
                access.IsExpired = true;
            }
        }
    }

    /// <summary>As when the server restarts.</summary>
    public void DropStreams()
    {
        lock (_lock)
        {
            foreach (var stream in _accounts.SelectMany(account => account.Devices).Where(device => !device.IsPhone).SelectMany(device => device.Streams))
            {
                stream.End();
            }
        }
    }

    /// <summary>States of commands by id, to compare with what the app shows.</summary>
    public Dictionary<string, CommandState> CommandStates()
    {
        lock (_lock)
        {
            return _accounts.SelectMany(account => account.Commands).ToDictionary(command => command.Id, command => command.State, StringComparer.Ordinal);
        }
    }

    private static void Check(bool isGood)
    {
        if (!isGood)
        {
            throw new Refusal(400, "invalid_request");
        }
    }

    private static string Name(string name)
    {
        name = name.Trim();
        Check(name.Length is >= 1 and <= 80);
        return name;
    }

    private static bool IsId(string id) => Id().IsMatch(id);

    private static bool IsEnvelope(string text, int most) => text.Length <= most && EnvelopeText().IsMatch(text);

    private static bool IsPublicKey(string text) => PublicKeyText().IsMatch(text);

    private static bool CanMove(CommandType type, CommandState from, CommandState to) =>
        (type == CommandType.Send || (from != CommandState.Sent && to != CommandState.Delivered)) && from switch
        {
            CommandState.Queued => true,
            CommandState.Accepted => to is not (CommandState.Queued or CommandState.Accepted),
            CommandState.Sent => to is CommandState.Delivered or CommandState.Failed,
            _ => false,
        };

    private static object Record<T>(string id, Synced<T> synced, Func<T, T> number)
        where T : class => synced.Value is { } value ? number(value) : new { id, deleted = true, synced.Seq };

    private static object UserOf(AccountState account) => new { account.Id, account.Email };

    /// <summary>Only the phone gets public keys.</summary>
    private static Dictionary<string, object?> DeviceOf(DeviceState device, DeviceState viewer)
    {
        var fields = new Dictionary<string, object?>
        {
            ["id"] = device.Id,
            ["kind"] = device.Kind,
            ["name"] = device.Name,
            ["createdAt"] = device.CreatedAt,
            ["lastSeenAt"] = device.LastSeenAt,
            ["current"] = device == viewer,
            ["pushEnabled"] = false,
        };
        if (viewer.IsPhone)
        {
            fields["publicKey"] = device.PublicKey;
        }

        return fields;
    }

    private static PhoneStatus PhoneOf(AccountState account) => new(account.Phone?.Streams.Count > 0, account.Phone?.LastSeenAt);

    private static void PhoneSeen(AccountState account, EventStream? except = null)
    {
        foreach (var stream in account.Devices.SelectMany(device => device.Streams).Where(stream => stream != except))
        {
            stream.Send("phone", PhoneOf(account));
        }
    }

    private static void Changed(AccountState account)
    {
        foreach (var stream in account.Devices.SelectMany(device => device.Streams))
        {
            stream.Send("change", new { account.Seq });
        }
    }

    private static void Revoke(AccountState account, DeviceState device)
    {
        account.Devices.Remove(device);
        foreach (var stream in device.Streams)
        {
            stream.End();
        }
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$")]
    private static partial Regex Id();

    [GeneratedRegex("^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$")]
    private static partial Regex CommandId();

    [GeneratedRegex("^[a-z0-9_]{1,64}$")]
    private static partial Regex ErrorText();

    [GeneratedRegex(@"^v1\.[1-9][0-9]*\.[A-Za-z0-9_-]{16}\.[A-Za-z0-9_-]{22,}$")]
    private static partial Regex EnvelopeText();

    [GeneratedRegex(@"^[A-Za-z0-9_-]{16}\.[A-Za-z0-9_-]{22,}$")]
    private static partial Regex WrappedText();

    [GeneratedRegex("^B[A-Za-z0-9_-]{86}$")]
    private static partial Regex PublicKeyText();

    private object Issue(AccountState account, DeviceState device)
    {
        string accessToken = Tokens.Create(), refreshToken = Tokens.Create();
        _access[accessToken] = new(account, device, refreshToken);
        _refresh[refreshToken] = new(account, device);
        device.UnusedSession = refreshToken;
        return new { accessToken, refreshToken, user = UserOf(account), device = DeviceOf(device, device) };
    }

    private PairingState Find(string id) =>
        _pairings.TryGetValue(id, out var pairing) && pairing.ExpiresAt > Clock.Now() ? pairing : throw new Refusal(404, "pairing_not_found");

    /// <summary>One that is already as asked keeps its seq, and an id in both lists ends deleted.</summary>
    private object Put<T>(AccountState account, Dictionary<string, Synced<T>> records, IEnumerable<(string Id, T Value)> values, IReadOnlyList<string> deleted)
        where T : class
    {
        lock (_lock)
        {
            var wanted = new Dictionary<string, T?>(StringComparer.Ordinal);
            foreach (var (id, value) in values)
            {
                wanted[id] = value;
            }

            foreach (var id in deleted)
            {
                wanted[id] = null;
            }

            var before = account.Seq;
            foreach (var (id, value) in wanted)
            {
                if (!Equals(records.GetValueOrDefault(id)?.Value, value))
                {
                    records[id] = new(++account.Seq, value);
                }
            }

            if (account.Seq != before)
            {
                Changed(account);
            }

            return new { account.Seq };
        }
    }

    /// <summary>Moves a command. <paramref name="next"/> gives null to refuse. A queued one past its time expires first.</summary>
    private Command Step(AccountState account, string id, Func<Command, Command?> next)
    {
        lock (_lock)
        {
            var index = account.Commands.FindIndex(command => command.Id == id);
            var command = index < 0 ? throw new Refusal(404, "command_not_found") : account.Commands[index];
            var before = command;
            if (command.State == CommandState.Queued && command.ExpiresAt <= Clock.Now())
            {
                command = command with { State = CommandState.Expired };
            }

            var moved = next(command);
            command = moved ?? command;
            if (command != before)
            {
                command = command with { Seq = ++account.Seq };
                account.Commands[index] = command;
                Changed(account);
            }

            return moved is null ? throw new Refusal(409, "invalid_transition") : command;
        }
    }
}

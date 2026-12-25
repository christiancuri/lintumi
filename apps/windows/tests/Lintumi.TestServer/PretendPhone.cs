using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Lintumi.Core;

namespace Lintumi.TestServer;

/// <summary>What happens to the texts that the pretend phone is asked to send.</summary>
internal enum SendAnswer
{
    Deliver,
    Fail,
    Uncertain,
    Expire,

    /// <summary>Commands wait, as when the phone does not wake up.</summary>
    Hold,
}

/// <summary>A command the phone carried out, opened with the real keys.</summary>
internal sealed record DoneCommand(
    string Id, CommandType Type, IReadOnlyList<string>? Addresses = null, string? Body = null, int? Sim = null, string? SimId = null, string? ConversationId = null,
    long? UpTo = null, IReadOnlyList<string>? MessageIds = null);

/// <summary>A file of a text.</summary>
internal sealed record PhoneFile(string Name, string Mime, byte[] Bytes);

/// <summary>
/// Plays the part of the Android app, over HTTP and with invented data: against the stand-in or a real API on this machine.
/// </summary>
internal sealed class PretendPhone : IDisposable
{
    /// <summary>Texts to this number always fail.</summary>
    public const string FailingNumber = "+15550100099";

    private readonly Uri _server;
    private readonly ApiClient _api;
    private readonly MemorySecretStore _secrets;
    private readonly string _password;
    private readonly string _installId = Guid.NewGuid().ToString();
    private readonly HttpClient _uploads = new();

    /// <summary>One thing at a time, as on the real one.</summary>
    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly Dictionary<string, (Message Record, MessagePayload Payload)> _texts = new(StringComparer.Ordinal);

    /// <summary>Public keys read from QR codes, by device.</summary>
    private readonly ConcurrentDictionary<string, string> _deviceKeys = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<DoneCommand> _done = new();
    private readonly Dictionary<int, string> _lines = [];
    private readonly HashSet<string> _seen = new(StringComparer.Ordinal);
    private CancellationTokenSource? _online;
    private Task _listening = Task.CompletedTask;
    private int _epoch = 1;
    private int _rows;

    private PretendPhone(Uri server, ApiClient api, MemorySecretStore secrets, AccountBundle bundle, string password)
    {
        _server = server;
        _api = api;
        _secrets = secrets;
        _password = password;
        Bundle = bundle;
    }

    public AccountBundle Bundle { get; private set; }

    public SendAnswer Answer { get; set; }

    /// <summary>Between the steps of a text, so that a person can see them.</summary>
    public TimeSpan Pace { get; set; }

    public IReadOnlyList<DoneCommand> Done => [.. _done];

    public IReadOnlyCollection<string> LinkedDevices => [.. _deviceKeys.Keys];

    public bool IsOnline => _online is not null;

    public static async Task<PretendPhone> RegisterAsync(Uri server, ITransport transport)
    {
        if (!server.IsLoopback)
        {
            throw new ArgumentException("The pretend phone only talks to an API on this machine.");
        }

        var password = Guid.NewGuid().ToString();
        var secrets = new MemorySecretStore();
        var accounts = new AccountStore(secrets);
        var session = await new ApiClient(server, transport, accounts, null).CallAsync<Session>(
            "POST",
            "auth/register",
            new
            {
                email = $"pc-test-{Guid.NewGuid()}@example.com",
                password,
                device = new { kind = "android", name = "Test phone", installId = Guid.NewGuid().ToString() },
            },
            auth: false);
        var bundle = new AccountBundle { V = 1, Epoch = 1, Keys = new Dictionary<string, string> { ["1"] = NewKey() }, ConvKey = NewKey() };
        var account = new Account
        {
            UserId = session.User.Id,
            Email = session.User.Email,
            DeviceId = session.Device.Id,
            AccessToken = session.AccessToken,
            RefreshToken = session.RefreshToken,
            Bundle = bundle,
        };
        accounts.Save(account);
        return new(server, new ApiClient(server, transport, accounts, account), secrets, bundle, password);
    }

    // Devices

    /// <summary>Links the device that shows this QR code. Returns its id.</summary>
    public async Task<string> ApproveAsync(PairingLink link)
    {
        var pairing = await _api.CallAsync<Pairing>("GET", "pairings/" + link.PairingId);
        if (pairing.PublicKey != link.PublicKey)
        {
            throw new ArgumentException("The server changed the public key.");
        }

        var wrapped = Wrap.Seal(CoreJson.Encode(Bundle), link.PublicKey, WrapContext.Pair(link.PairingId, link.Secret));
        var approved = await _api.CallAsync<Approved>("POST", $"pairings/{link.PairingId}/approve", wrapped);
        _deviceKeys[approved.Device.Id] = link.PublicKey;
        return approved.Device.Id;
    }

    public async Task UnlinkAsync(string deviceId)
    {
        await _api.SendAsync("DELETE", "devices/" + deviceId);
        _deviceKeys.TryRemove(deviceId, out _);
    }

    /// <summary>A new key, as after an unlink, for every device still linked.</summary>
    public Task RotateAsync() => InTurnAsync(async () =>
    {
        var next = With(Bundle, _epoch + 1);
        await SendKeysAsync(next);
        Bundle = next;
    });

    /// <summary>
    /// A new key that does not continue the old ones, as a dishonest server could make. A text sealed with it makes the
    /// devices ask for it at once.
    /// </summary>
    public Task ForgeAsync() => InTurnAsync(async () =>
    {
        var epoch = _epoch + 1;
        var name = epoch.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var forged = new AccountBundle { V = 1, Epoch = epoch, Keys = new Dictionary<string, string> { [name] = NewKey() }, ConvKey = NewKey() };
        await SendKeysAsync(forged);
        var payload = new MessagePayload { Addresses = ["Nobody"], From = "Nobody", Body = "Nobody can read this.", Sim = 1 };
        await PutAsync([Record("forged-" + name, payload, bundle: forged)]);
    });

    public async Task DeleteAccountAsync()
    {
        await GoOfflineAsync();
        await _api.SendAsync("DELETE", "me", new { password = _password });
    }

    // Texts

    /// <summary>A text arrives on the phone. Returns its id.</summary>
    public async Task<string> ReceiveAsync(string from, string body, int? sim = 1, PhoneFile? file = null)
    {
        Attachment? attachment = null;
        if (file is not null)
        {
            attachment = new Attachment(Guid.NewGuid().ToString(), file.Mime, file.Name, file.Bytes.Length);
            await UploadAsync(attachment.Id, file.Bytes);
        }

        var id = "";
        await InTurnAsync(async () =>
        {
            id = Keep(new MessagePayload
            {
                Addresses = [from],
                From = from,
                Body = body,
                Sim = sim,
                SimId = LineId(sim),
                Attachments = attachment is null ? null : [attachment],
            });
            await PutAsync([_texts[id].Record]);
        });
        return id;
    }

    /// <summary>The lines in the phone. One that is no longer named stays known, without a place.</summary>
    public Task PutLinesAsync(params SimPayload[] lines) => InTurnAsync(async () =>
    {
        _lines.Clear();
        foreach (var line in lines)
        {
            // The number stands for the card, which the real one knows by an id of Android.
            var id = RecordId.Make(Bundle.ConvKey, RecordId.SimText(_installId, line.Number ?? $"{line.Slot}"));
            if (line.Slot is { } slot)
            {
                _lines[slot] = id;
            }

            var record = new SimRecord { Id = id, Payload = new KeyRing(Bundle).Seal(CoreJson.Encode(line), EnvelopeKind.Sim, id), Seq = 0 };
            await _api.SendAsync("PUT", "sync/sims", new { sims = new[] { record }, deleted = Array.Empty<string>() });
        }
    });

    /// <summary>History, as after the first sign-in.</summary>
    public Task AddAsync(IReadOnlyList<SampleConversation> conversations) => InTurnAsync(async () =>
    {
        var people = conversations.SelectMany(conversation => conversation.People).Where(person => person.Name.Length > 0).DistinctBy(person => person.Address);
        var contacts = people.Select(person =>
        {
            var id = RecordId.Make(Bundle.ConvKey, RecordId.ContactText(person.Address.ToLowerInvariant()));
            var json = CoreJson.Encode(new ContactPayload(person.Address, person.Name));
            return new Contact { Id = id, Payload = new KeyRing(Bundle).Seal(json, EnvelopeKind.Contact, id), Seq = 0 };
        }).ToArray();
        await _api.SendAsync("PUT", "sync/contacts", new { contacts, deleted = Array.Empty<string>() });

        var records = new List<Message>();
        foreach (var conversation in conversations)
        {
            var addresses = conversation.People.Select(person => person.Address).ToValueList();
            foreach (var text in conversation.Texts)
            {
                var payload = new MessagePayload
                {
                    Addresses = addresses,
                    From = text.IsMine ? null : text.From ?? addresses[0],
                    Body = text.Body,
                    Sim = conversation.Sim,
                    SimId = LineId(conversation.Sim),
                };
                var age = TimeSpan.FromMinutes(text.MinutesAgo);
                var id = text.IsMine
                    ? Keep(payload, Direction.Outgoing, MessageStatus.Delivered, age, isRead: true)
                    : Keep(payload, age: age, isRead: !text.IsUnread);
                records.Add(_texts[id].Record);
            }
        }

        await PutAsync(records);
    });

    // Commands

    public void GoOnline()
    {
        if (_online is null)
        {
            _online = new();
            _listening = ListenAsync(_online.Token);
        }
    }

    public async Task GoOfflineAsync()
    {
        if (_online is { } online)
        {
            await online.CancelAsync();
            await _listening;
            online.Dispose();
            _online = null;
        }
    }

    /// <summary>Carries out what is pending.</summary>
    public Task WorkAsync() => InTurnAsync(async () =>
    {
        if (Answer == SendAnswer.Hold)
        {
            return;
        }

        foreach (var command in await PendingAsync())
        {
            if (_seen.Add(command.Id))
            {
                await CarryOutAsync(command);
            }
        }
    });

    // One step at a time, for tests that play the phone themselves

    public async Task<IReadOnlyList<Command>> PendingAsync() => (await _api.CallAsync<Pending>("GET", "commands/pending")).Commands;

    public async Task<Command> PendingAsync(CommandType type)
    {
        while (true)
        {
            if ((await PendingAsync()).FirstOrDefault(command => command.Type == type) is { } found)
            {
                return found;
            }

            await Task.Delay(50);
        }
    }

    public Task MoveAsync(Command command, CommandState state, string? messageId = null, string? errorCode = null)
    {
        var body = new Dictionary<string, string> { ["state"] = Wire<CommandState>.Name(state) };
        if (messageId is not null)
        {
            body["messageId"] = messageId;
        }

        if (errorCode is not null)
        {
            body["errorCode"] = errorCode;
        }

        return _api.SendAsync("POST", $"commands/{command.Id}/state", body);
    }

    public Task PutAsync(
        string id, MessagePayload payload, Direction direction = Direction.Incoming, MessageStatus status = MessageStatus.Received,
        TimeSpan age = default) => PutAsync([Record(id, payload, direction, status, age)]);

    public Task DeleteAsync(params string[] ids) =>
        _api.SendAsync("PUT", "sync/messages", new { messages = Array.Empty<Message>(), deleted = ids });

    /// <summary>Any call of the contract, as the phone.</summary>
    public Task<ApiResponse> CallAsync(string method, string path, object? body = null) => _api.SendAsync(method, path, body);

    public void Dispose()
    {
        _online?.Cancel();
        _online?.Dispose();
        _uploads.Dispose();
        _turn.Dispose();
    }

    private string? LineId(int? sim) => sim is { } slot ? _lines.GetValueOrDefault(slot) : null;

    private static string NewKey() => Base64Url.Encode(RandomNumberGenerator.GetBytes(32));

    private static AccountBundle With(AccountBundle bundle, int epoch) => bundle with
    {
        Epoch = epoch,
        Keys = new Dictionary<string, string>(bundle.Keys) { [epoch.ToString(System.Globalization.CultureInfo.InvariantCulture)] = NewKey() },
    };

    /// <summary>As the real phone, in Brazil, writes a number that was typed without its country.</summary>
    private static string Normalize(string address)
    {
        var digits = Addresses.Digits(address);
        return !Addresses.IsPhone(address) ? address.Trim()
            : address.StartsWith('+') ? "+" + digits
            : digits.Length <= 9 ? "+5511" + digits
            : "+55" + digits.TrimStart('0');
    }

    private async Task InTurnAsync(Func<Task> work)
    {
        await _turn.WaitAsync();
        try
        {
            await work();
        }
        finally
        {
            _turn.Release();
        }
    }

    private async Task SendKeysAsync(AccountBundle bundle)
    {
        var entries = _deviceKeys.Select(pair =>
        {
            var wrapped = Wrap.Seal(CoreJson.Encode(bundle), pair.Value, WrapContext.Rotate(pair.Key, bundle.Epoch));
            return new { deviceId = pair.Key, wrapped.PublicKey, wrapped.Wrapped };
        }).ToArray();
        await _api.SendAsync("POST", "keys/rotate", new { bundle.Epoch, entries });
        _epoch = bundle.Epoch;
    }

    private async Task UploadAsync(string id, byte[] bytes)
    {
        // Refreshes the session first if it needs that: what follows does not go through the client, which only speaks JSON.
        await _api.SendAsync("GET", "me");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(_server, "/api/v1/attachments/" + id));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", new AccountStore(_secrets).Load()!.AccessToken);
        request.Headers.Add("x-lintumi-epoch", Bundle.Epoch.ToString(System.Globalization.CultureInfo.InvariantCulture));
        request.Content = new ByteArrayContent(new KeyRing(Bundle).SealAttachment(bytes, id));
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        using var response = await _uploads.SendAsync(request);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Remembers a text of this phone. Returns its id.</summary>
    private string Keep(
        MessagePayload payload, Direction direction = Direction.Incoming, MessageStatus status = MessageStatus.Received, TimeSpan age = default,
        bool isRead = false)
    {
        var row = (++_rows).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var id = RecordId.Make(Bundle.ConvKey, RecordId.MessageText(_installId, "sms", row));
        var conversation = RecordId.Make(Bundle.ConvKey, RecordId.ConversationText(payload.Addresses.Select(address => address.ToLowerInvariant())));
        _texts[id] = (Record(id, payload, direction, status, age, isRead, conversation), payload);
        return id;
    }

    private Message Record(
        string id, MessagePayload payload, Direction direction = Direction.Incoming, MessageStatus status = MessageStatus.Received,
        TimeSpan age = default, bool isRead = false, string conversation = "conversation", AccountBundle? bundle = null) => new()
        {
            Id = id,
            ConversationId = conversation,
            Direction = direction,
            At = (DateTimeOffset.UtcNow - age).ToUnixTimeMilliseconds(),
            Read = isRead,
            Status = status,
            Payload = new KeyRing(bundle ?? Bundle).Seal(CoreJson.Encode(payload), EnvelopeKind.Message, id),
            Seq = 0,
        };

    private async Task PutAsync(IReadOnlyList<Message> messages)
    {
        foreach (var some in messages.Chunk(200))
        {
            await _api.SendAsync("PUT", "sync/messages", new { messages = some, deleted = Array.Empty<string>() });
        }
    }

    private async Task ListenAsync(CancellationToken cancellation)
    {
        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                await using var live = await _api.EventsAsync(cancellation);
                var parser = new EventParser();
                await foreach (var chunk in live.ReadAsync(cancellation))
                {
                    if (parser.Push(chunk).Any(found => found.Name == "change"))
                    {
                        await WorkAsync();
                    }
                }
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error) when (error is HttpRequestException or IOException or TimeoutException or ApiException)
            {
                Console.Error.WriteLine("The phone lost its connection: " + error.GetType().Name);
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), CancellationToken.None);
        }
    }

    private async Task CarryOutAsync(Command command)
    {
        var json = new KeyRing(Bundle).Open(command.Payload, EnvelopeKind.Command(command.Type, command.ExpiresAt), command.Id);
        switch (command.Type)
        {
            case CommandType.Send:
                var send = CoreJson.Decode<SendPayload>(json);
                _done.Enqueue(new(command.Id, command.Type, send.Addresses, send.Body, send.Sim, send.SimId));
                await SendTextAsync(command, send);
                break;
            case CommandType.MarkRead:
                var read = CoreJson.Decode<MarkReadPayload>(json);
                _done.Enqueue(new(command.Id, command.Type, ConversationId: read.ConversationId, UpTo: read.UpTo));
                await MoveAsync(command, CommandState.Accepted);
                await MarkReadAsync(read);
                await MoveAsync(command, CommandState.Sent);
                break;
            default:
                var delete = CoreJson.Decode<DeletePayload>(json);
                _done.Enqueue(new(command.Id, command.Type, ConversationId: delete.ConversationId, MessageIds: delete.MessageIds));
                await MoveAsync(command, CommandState.Accepted);
                await Task.Delay(Pace);
                var ids = delete.MessageIds?.ToArray()
                    ?? [.. _texts.Where(pair => pair.Value.Record.ConversationId == delete.ConversationId).Select(pair => pair.Key)];
                foreach (var id in ids)
                {
                    _texts.Remove(id);
                }

                await DeleteAsync(ids);
                await MoveAsync(command, CommandState.Sent);
                break;
        }
    }

    private async Task MarkReadAsync(MarkReadPayload read)
    {
        var changed = _texts.Values.Where(text =>
            text.Record.ConversationId == read.ConversationId && text.Record.At <= read.UpTo && !text.Record.Read).ToList();
        foreach (var (record, payload) in changed)
        {
            _texts[record.Id] = (record with { Read = true }, payload);
        }

        await PutAsync([.. changed.Select(text => _texts[text.Record.Id].Record)]);
    }

    private async Task SendTextAsync(Command command, SendPayload send)
    {
        await Task.Delay(Pace);
        if (Answer == SendAnswer.Expire)
        {
            await MoveAsync(command, CommandState.Expired);
            return;
        }

        await MoveAsync(command, CommandState.Accepted);
        await Task.Delay(Pace);
        if (send.SimId is not null && !_lines.ContainsValue(send.SimId))
        {
            await MoveAsync(command, CommandState.Failed, errorCode: "sim_missing");
            return;
        }

        var addresses = send.Addresses.Select(Normalize).ToValueList();
        if (Answer == SendAnswer.Uncertain || Answer == SendAnswer.Fail || addresses.Contains(FailingNumber))
        {
            // Without a reason, like the real one when the SIM refuses.
            await MoveAsync(command, Answer == SendAnswer.Uncertain ? CommandState.Uncertain : CommandState.Failed);
            return;
        }

        var id = Keep(
            new MessagePayload { Addresses = addresses, Body = send.Body, Sim = send.Sim ?? 1, SimId = send.SimId ?? LineId(send.Sim ?? 1), CommandId = command.Id },
            Direction.Outgoing,
            MessageStatus.Sent,
            isRead: true);
        await PutAsync([_texts[id].Record]);
        await MoveAsync(command, CommandState.Sent, id);
        await Task.Delay(Pace);
        _texts[id] = (_texts[id].Record with { Status = MessageStatus.Delivered }, _texts[id].Payload);
        await PutAsync([_texts[id].Record]);
        await MoveAsync(command, CommandState.Delivered, id);
    }

    private sealed record Pending(IReadOnlyList<Command> Commands);

    private sealed record Pairing(string PublicKey);

    private sealed record Approved(Device Device);
}

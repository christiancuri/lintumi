using System.Globalization;
using System.Threading.Channels;
using Lintumi.Core;
using Lintumi.Desktop.Localization;
using Lintumi.Desktop.Popup;
using Lintumi.Desktop.Settings;

namespace Lintumi.Desktop.Tests;

/// <summary>A model with everything around it made up.</summary>
internal sealed class Stage
{
    public Stage(string language = "en-US", bool isLinked = true)
    {
        Preferences = new Preferences(new SettingsFile(null), new Strings([language], CultureInfo.GetCultureInfo(language)));
        Model = new AppModel(new AppServices(
            Preferences, Accounts, Sessions, Popup, Clipboard, Shell, (action, _) => Errors.Add(action), Time));
        if (isLinked)
        {
            Accounts.Value = new Account();
        }
    }

    public ManualTime Time { get; } = new();

    public Preferences Preferences { get; }

    public FakeAccounts Accounts { get; } = new();

    public FakeSessions Sessions { get; } = new();

    public FakePopup Popup { get; } = new();

    public FakeClipboard Clipboard { get; } = new();

    public FakeShell Shell { get; } = new();

    public List<string> Errors { get; } = [];

    public AppModel Model { get; }

    public FakeSession Session => Sessions.Opened[^1];

    /// <summary>Linked, with these texts.</summary>
    public async Task StartAsync(params PlainMessage[] messages)
    {
        Model.Start();
        await ShowAsync(messages);
    }

    public Task ShowAsync(params PlainMessage[] messages) => ShowAsync(Texts.Inbox(messages));

    public async Task ShowAsync(Inbox inbox)
    {
        Session.Emit(new SyncEvent.InboxChanged(inbox));
        await UiThread.UntilAsync(() => ReferenceEquals(Model.Inbox, inbox));
    }
}

internal static class Texts
{
    public const string Marina = "+15550100001";
    public const string Bank = "40404";

    public static readonly DateTimeOffset Noon = new(2026, 3, 18, 12, 0, 0, TimeSpan.Zero);

    public static readonly Person[] People = [new("Marina Sales", Marina), new("Tomás Rey", "+15550100002")];

    public static PlainMessage In(string id, string from, string body, DateTimeOffset? at = null, int? sim = null, bool isRead = false, string? conversation = null) =>
        Make(id, conversation ?? from, Direction.Incoming, [from], from, body, at, sim, isRead);

    public static PlainMessage Out(string id, string to, string body, DateTimeOffset? at = null) =>
        Make(id, to, Direction.Outgoing, [to], null, body, at, null, true);

    public static PlainCommand Sending(string id, string to, string body, CommandState state) => new(
        new Command
        {
            Id = id,
            Type = CommandType.Send,
            Payload = "",
            State = state,
            CreatedAt = Noon.AddMinutes(30).ToUnixTimeMilliseconds(),
            ExpiresAt = Noon.AddDays(1).ToUnixTimeMilliseconds(),
            DeviceId = "pc",
            Seq = 0,
        },
        Send: new SendPayload([to], body));

    public static Inbox Inbox(IEnumerable<PlainMessage> messages, params PlainCommand[] commands) =>
        Core.Inbox.Build(messages, People, commands, now: Noon.AddHours(1));

    private static PlainMessage Make(
        string id, string conversation, Direction direction, ValueList<string> addresses, string? from, string body, DateTimeOffset? at, int? sim, bool isRead) => new(
        new Message
        {
            Id = id,
            ConversationId = conversation,
            Direction = direction,
            At = (at ?? Noon).ToUnixTimeMilliseconds(),
            Read = isRead,
            Status = direction == Direction.Incoming ? MessageStatus.Received : MessageStatus.Sent,
            Payload = "",
            Seq = 0,
        },
        new MessagePayload { Addresses = addresses, From = from, Body = body, Sim = sim });
}

internal sealed class FakeAccounts : IAccountStore
{
    public Account? Value { get; set; }

    public bool IsBroken { get; set; }

    public Account? Load() => IsBroken ? throw new InvalidDataException() : Value;

    public void Save(Account account) => Value = account;

    public void Delete() => Value = null;
}

internal sealed class FakeSessions : ISessionSource
{
    public List<FakeSession> Opened { get; } = [];

    public List<Uri> Offers { get; } = [];

    /// <summary>What the phone answers each time it is asked.</summary>
    public Func<Task<Account?>> Claim { get; set; } = () => Task.FromResult<Account?>(null);

    public bool IsOffline { get; set; }

    public ManualTime? Time { get; set; }

    public ISession Open(Account account, Uri server)
    {
        Opened.Add(new FakeSession());
        return Opened[^1];
    }

    public Task<ShownCode> OfferAsync(Uri server, string deviceName, CancellationToken cancellation)
    {
        if (IsOffline)
        {
            throw new HttpRequestException();
        }

        Offers.Add(server);
        return Task.FromResult(new ShownCode("code " + Offers.Count, Time!.GetUtcNow().AddMinutes(2), _ => Claim()));
    }
}

internal sealed class FakeSession : ISession
{
    private readonly Channel<SyncEvent> _events = Channel.CreateUnbounded<SyncEvent>();

    /// <summary>What it was asked, in order.</summary>
    public List<string> Calls { get; } = [];

    public Exception? Failure { get; set; }

    public byte[] File { get; set; } = [];

    public IAsyncEnumerable<SyncEvent> Events => _events.Reader.ReadAllAsync();

    public void Emit(SyncEvent change) => _events.Writer.TryWrite(change);

    public Task RunAsync(CancellationToken cancellation) => Task.CompletedTask;

    public void Reconnect() => Calls.Add("reconnect");

    public Task UnlinkAsync() => Note("unlink");

    public async Task<string> SendAsync(IReadOnlyList<string> addresses, string body, int? sim)
    {
        await Note($"send {string.Join(',', addresses)} {sim} {body}");
        return "sent";
    }

    public Task CancelAsync(string commandId) => Note("cancel " + commandId);

    public Task DismissAsync(string commandId) => Note("dismiss " + commandId);

    public Task MarkReadAsync(string conversationId) => Note("read " + conversationId);

    public Task DeleteConversationAsync(string conversationId) => Note("delete all " + conversationId);

    public Task DeleteMessageAsync(string messageId) => Note("delete " + messageId);

    public Task SetArchivedAsync(bool archived, string conversationId) => Note($"archive {archived} {conversationId}");

    public async Task<byte[]> AttachmentAsync(string attachmentId)
    {
        await Note("attachment " + attachmentId);
        return File;
    }

    public ValueTask DisposeAsync()
    {
        Calls.Add("close");
        return ValueTask.CompletedTask;
    }

    private Task Note(string call)
    {
        Calls.Add(call);
        return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
    }
}

internal sealed class FakePopup : IPopup
{
    public PopupContent? Content { get; private set; }

    public Action? Action { get; private set; }

    public TimeSpan? Duration { get; private set; }

    public void Show(PopupContent content, Action? action = null, TimeSpan? duration = null) => (Content, Action, Duration) = (content, action, duration);

    public void Dismiss() => Content = null;
}

internal sealed class FakeClipboard : IClipboard
{
    public string? Text { get; private set; }

    public bool IsSecret { get; private set; }

    public bool IsBusy { get; set; }

    public long ChangeCount { get; private set; }

    public void SetText(string text) => Set(text, isSecret: false);

    public void SetSecret(string text) => Set(text, isSecret: true);

    public bool TryClear(long changeCount)
    {
        if (ChangeCount == changeCount)
        {
            Text = null;
        }

        return true;
    }

    private void Set(string text, bool isSecret)
    {
        if (IsBusy)
        {
            throw new ClipboardBusyException();
        }

        (Text, IsSecret, ChangeCount) = (text, isSecret, ChangeCount + 1);
    }
}

internal sealed class FakeShell : IDesktopShell
{
    public int MainShown { get; private set; }

    public Uri? Opened { get; private set; }

    public string? SavePath { get; set; }

    public string? Suggested { get; private set; }

    public string? Marked { get; private set; }

    public void ShowMain() => MainShown++;

    public void ShowSettings(SettingsPane? pane)
    {
    }

    public int Sounds { get; private set; }

    public void OpenLink(Uri url) => Opened = url;

    public void PlayCodeSound() => Sounds++;

    public Task<string?> PickSavePathAsync(string fileName)
    {
        Suggested = fileName;
        return Task.FromResult(SavePath);
    }

    public void MarkAsReceived(string path) => Marked = path;
}

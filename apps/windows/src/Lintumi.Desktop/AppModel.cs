using Lintumi.Core;
using Lintumi.Desktop.Localization;
using Lintumi.Desktop.Popup;
using Lintumi.Desktop.Settings;
using Lintumi.Desktop.ViewModels;

namespace Lintumi.Desktop;

public enum AppPhase
{
    Starting,
    Unlinked,
    Linked,
}

public enum AppSection
{
    Messages,
    Codes,
    Contacts,
    Archive,
}

public abstract record LinkState
{
    public sealed record Preparing : LinkState;

    public sealed record Code(string Text) : LinkState;

    public sealed record Offline : LinkState;
}

/// <summary>Something that asks before it happens.</summary>
public abstract record Confirmation
{
    public sealed record DeleteConversation(string Id) : Confirmation;

    public sealed record DeleteMessage(string Id) : Confirmation;

    public sealed record Unlink : Confirmation;
}

/// <summary>
/// What the app shows and does. The sync engine works behind it, on its own. Used from the UI thread only; what follows an
/// <c>await</c> comes back to it.
/// </summary>
public sealed partial class AppModel : ObservableObject, IDisposable
{
    private readonly AppServices _services;
    private readonly CodeClipboard _codes;
    private readonly CancellationTokenSource _stopped = new();
    private ISession? _session;
    private Task _closing = Task.CompletedTask;
    private CancellationTokenSource? _running;
    private CancellationTokenSource? _linking;
    private AppPhase _phase;
    private LinkState _linkState = new LinkState.Preparing();
    private bool _wasUnlinked;
    private string _email = "";
    private Inbox _inbox = new();
    private PhoneStatus? _phone;
    private bool _isConnected;
    private DateTimeOffset? _syncedAt;
    private bool _isKeyRefused;
    private AppSection _section;
    private InboxFilter _filter;
    private string _query = "";
    private string? _selection;
    private bool _isWritingNew;
    private Confirmation? _confirmation;
    private string? _notice;
    private string? _copiedId;
    private bool _isWindowActive;
    private bool _isMainOpen;

    public AppModel(AppServices services)
    {
        _services = services;
        _codes = new CodeClipboard(services.Clipboard, services.Time);
        Times = new Times(T, services.Time);
    }

    /// <summary>The cursor goes to the search field.</summary>
    public event EventHandler? SearchRequested;

    public Preferences Preferences => _services.Preferences;

    public Strings T => _services.Preferences.Strings;

    public Times Times { get; }

    public AppPhase Phase { get => _phase; private set => Set(ref _phase, value); }

    /// <summary>The account or its records are here but do not open. Linking would throw them away.</summary>
    public bool IsLocked { get; private set; }

    public LinkState LinkState { get => _linkState; internal set => Set(ref _linkState, value); }

    /// <summary>The phone unlinked this PC while it was in use.</summary>
    public bool WasUnlinked { get => _wasUnlinked; private set => Set(ref _wasUnlinked, value); }

    public string Email { get => _email; internal set => Set(ref _email, value); }

    public Inbox Inbox { get => _inbox; private set => Set(ref _inbox, value); }

    public PhoneStatus? Phone { get => _phone; private set => Set(ref _phone, value); }

    public bool IsConnected { get => _isConnected; private set => Set(ref _isConnected, value); }

    public DateTimeOffset? SyncedAt { get => _syncedAt; private set => Set(ref _syncedAt, value); }

    /// <summary>The server gave a key that may not be the phone's. Only linking again helps.</summary>
    public bool IsKeyRefused { get => _isKeyRefused; private set => Set(ref _isKeyRefused, value); }

    public AppSection Section { get => _section; set => Set(ref _section, value); }

    public InboxFilter Filter { get => _filter; set => Set(ref _filter, value); }

    public string Query { get => _query; set => Set(ref _query, value); }

    /// <summary>The id of the open conversation.</summary>
    public string? Selection { get => _selection; private set => Set(ref _selection, value); }

    public bool IsWritingNew { get => _isWritingNew; set => Set(ref _isWritingNew, value); }

    public Confirmation? Confirmation { get => _confirmation; set => Set(ref _confirmation, value); }

    /// <summary>Why the last action did not work.</summary>
    public string? Notice { get => _notice; set => Set(ref _notice, value); }

    /// <summary>The code whose button says "Copied".</summary>
    public string? CopiedId { get => _copiedId; private set => Set(ref _copiedId, value); }

    public Conversation? Current => Inbox.Conversation(Selection);

    /// <summary>The main window has the focus: what is open in it is being read.</summary>
    public bool IsWindowActive
    {
        get => _isWindowActive;
        set
        {
            _isWindowActive = value;
            MarkSelectionRead();
        }
    }

    /// <summary>Linking runs only in front of somebody.</summary>
    public bool IsMainOpen
    {
        get => _isMainOpen;
        set
        {
            _isMainOpen = value;
            if (value)
            {
                StartLinking();
            }
            else
            {
                StopLinking();
            }
        }
    }

    // Session

    public void Start()
    {
        try
        {
            if (_services.Accounts.Load() is { } account)
            {
                Connect(account);
            }
            else
            {
                Phase = AppPhase.Unlinked;
            }
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // Never take a file that did not open for "not linked" and throw the data away.
            _services.LogError("cannot read the account", error);
            IsLocked = true;
            Phase = AppPhase.Unlinked;
            Notice = T["The account on this PC did not open. Quit lintumi and open it again."];
        }
    }

    /// <summary>The PC woke up.</summary>
    public void Wake() => _session?.Reconnect();

    /// <summary>The app quits. The code on the clipboard goes with it, and what was being written gets a moment.</summary>
    public async Task StopAsync()
    {
        ClearCode();
        Close();
        await _stopped.CancelAsync();
        await Task.WhenAny(_closing, Task.Delay(TimeSpan.FromSeconds(3)));
    }

    public void Dispose()
    {
        _stopped.Cancel();
        _stopped.Dispose();
        _running?.Dispose();
        _linking?.Dispose();
    }

    /// <summary>Follows a linked account until it ends.</summary>
    internal void Attach(ISession session)
    {
        _session = session;
        _running = CancellationTokenSource.CreateLinkedTokenSource(_stopped.Token);
        WasUnlinked = false;
        IsKeyRefused = false;
        Phase = AppPhase.Linked;
        _ = FollowAsync(session);
        _ = Quietly("notifications", RecallAsync());
        _ = Quietly("sync", session.RunAsync(_running.Token));
    }

    private void Connect(Account account)
    {
        try
        {
            var session = _services.Sessions.Open(account, Preferences.Server);
            Email = account.Email;
            Attach(session);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _services.LogError("cannot open the local records", error);
            IsLocked = true;
            Phase = AppPhase.Unlinked;
            Notice = T["Something went wrong. Try again."];
        }
    }

    private async Task FollowAsync(ISession session)
    {
        try
        {
            await foreach (var change in session.Events.WithCancellation(_stopped.Token))
            {
                // What an unlinked account still had to say does not matter.
                if (!ReferenceEquals(session, _session))
                {
                    return;
                }

                Handle(change);
            }
        }
        catch (OperationCanceledException)
        {
            // Quitting.
        }
    }

    private async Task UnlinkAsync()
    {
        if (_session is { } session)
        {
            await Quietly("unlink", session.UnlinkAsync());
        }

        Forget();
        StartLinking();
    }

    /// <summary>Lets go of the account's session. A new one waits until its files are closed.</summary>
    private void Close()
    {
        _running?.Cancel();
        _running = null;
        if (_session is { } session)
        {
            _session = null;
            _closing = Quietly("close", session.DisposeAsync().AsTask());
        }
    }

    private void Forget()
    {
        Close();
        _services.Popup.Dismiss();
        ForgetNotifications();
        _drafts.Clear();
        _simChoices.Clear();
        _lineChoices.Clear();
        Recipients.Clear();
        Selection = null;
        IsWritingNew = false;
        Query = "";
        Email = "";
        Phone = null;
        IsConnected = false;
        SyncedAt = null;
        IsKeyRefused = false;
        Inbox = new Inbox();
        Phase = AppPhase.Unlinked;
    }

    // Linking

    public void UseServer(string? server)
    {
        Preferences.CustomServer = server;
        StopLinking();
        StartLinking();
    }

    private void StartLinking()
    {
        if (Phase == AppPhase.Unlinked && IsMainOpen && _linking is null && !IsLocked)
        {
            _linking = CancellationTokenSource.CreateLinkedTokenSource(_stopped.Token);
            _ = LinkAsync(_linking.Token);
        }
    }

    private void StopLinking()
    {
        _linking?.Cancel();
        _linking = null;
    }

    /// <summary>Shows a code and waits for the phone, with a new one whenever it expires.</summary>
    private async Task LinkAsync(CancellationToken cancellation)
    {
        LinkState = new LinkState.Preparing();
        await _closing;
        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                var offer = await _services.Sessions.OfferAsync(Preferences.Server, Environment.MachineName, cancellation);
                cancellation.ThrowIfCancellationRequested();
                LinkState = new LinkState.Code(offer.Text);
                while (_services.Time.GetUtcNow() < offer.ExpiresAt - TimeSpan.FromSeconds(5))
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), _services.Time, cancellation);
                    if (await ClaimAsync(offer, cancellation) is { } account)
                    {
                        _linking = null;
                        Connect(account);
                        return;
                    }
                }
            }
            catch (CodeSpentException)
            {
                LinkState = new LinkState.Preparing();
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                _services.LogError("cannot make a code", error);
                LinkState = new LinkState.Offline();
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), _services.Time, cancellation);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }

    /// <summary>A network hiccup keeps the code on the screen: the phone may be about to scan it.</summary>
    private static async Task<Account?> ClaimAsync(ShownCode offer, CancellationToken cancellation)
    {
        try
        {
            return await offer.ClaimAsync(cancellation);
        }
        catch (Exception error) when (IsNetwork(error) && !cancellation.IsCancellationRequested)
        {
            return null;
        }
    }

    // Events

    private void Handle(SyncEvent change)
    {
        switch (change)
        {
            case SyncEvent.InboxChanged(var inbox):
                Update(inbox);
                break;
            case SyncEvent.PhoneChanged(var phone):
                Phone = phone;
                break;
            case SyncEvent.Connected(var isConnected):
                IsConnected = isConnected;
                break;
            case SyncEvent.Synced(var date):
                SyncedAt = date;
                break;
            case SyncEvent.KeyRefused(var isRefused):
                IsKeyRefused = isRefused;
                break;
            case SyncEvent.Arrived(var item, var sender):
                Arrived(item, sender);
                break;
            case SyncEvent.Missed(var ids):
                NotifyMissed(ids);
                break;
            case SyncEvent.Ended:
                Forget();
                WasUnlinked = true;
                StartLinking();
                break;
        }
    }

    private void Update(Inbox next)
    {
        var old = Current;
        // A text to a new number moves to the conversation that the phone made for it.
        if (Selection is not null && next.Conversation(Selection) is null && old is not null)
        {
            var moved = old.Items.Any(item => item.CommandId is not null) ? next.ConversationWith(old.Addresses)?.Id : null;
            Inbox = next;
            Selection = moved;
        }
        else
        {
            Inbox = next;
        }

        _loaded.TrySetResult();
        MarkSelectionRead();
        FollowReplies();
    }

    private void Arrived(ChatItem item, string sender)
    {
        var source = Source(sender, item.Sim, item.SimId);
        if (item.Code is not null)
        {
            PlaySound();
        }

        if (!ShowCard(item, source))
        {
            Notify(item, sender, hasSound: item.Code is not null && Preferences.PlaysSound);
        }
    }

    /// <summary>Codes and links have a card of our own. False for the rest, and when the user does not want it.</summary>
    private bool ShowCard(ChatItem item, string source)
    {
        if (item.Code is { } code)
        {
            if (Preferences.CopiesCodes)
            {
                if (!CopyCode(item) || !Preferences.ShowsCodes)
                {
                    return false;
                }

                _services.Popup.Show(CopiedCard(source));
                return true;
            }

            if (!Preferences.ShowsCodes)
            {
                return false;
            }

            _services.Popup.Show(new PopupContent.Code(code, source), () =>
            {
                if (CopyCode(item))
                {
                    _services.Popup.Show(CopiedCard(source), duration: PopupContent.Glance);
                }
            });
            return true;
        }

        if (!Preferences.ShowsCodes || LinkDetector.Find(item.Body) is not { } url)
        {
            return false;
        }

        _services.Popup.Show(new PopupContent.Link(url, source), () =>
        {
            _services.Shell.OpenLink(url);
            _services.Popup.Dismiss();
        });
        return true;
    }

    internal PopupContent CopiedCard(string source) =>
        new PopupContent.Copied(Preferences.ClearsClipboard ? T["Clears from the clipboard in 90 s"] : source);

    internal string Source(string sender, int? sim, string? simId) =>
        Inbox.MarkOf(sim, simId) is { } line ? T.Format("{0}, to {1}", sender, line.Name)
        : Inbox.Lines.Count == 0 && sim is { } number ? T.Format("{0}, to SIM {1}", sender, number)
        : sender;

    /// <summary>No answer from the server, as opposed to an answer that says no.</summary>
    private static bool IsNetwork(Exception error) => error is HttpRequestException or TaskCanceledException or TimeoutException;

    private async Task Quietly(string action, Task work)
    {
        try
        {
            await work;
        }
        catch (OperationCanceledException)
        {
            // Quitting, or another account.
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _services.LogError(action, error);
        }
    }
}

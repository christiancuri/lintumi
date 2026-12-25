using Lintumi.Core;
using Lintumi.Desktop.Notifications;
using Lintumi.Desktop.Popup;
using Lintumi.Desktop.Settings;

namespace Lintumi.Desktop;

/// <summary>What the screen models need from Windows.</summary>
public interface IDesktopShell
{
    void ShowMain();

    /// <param name="pane">Null keeps the pane of the last time.</param>
    void ShowSettings(SettingsPane? pane);

    void OpenLink(Uri url);

    /// <summary>What is heard when a code arrives.</summary>
    void PlayCodeSound();

    /// <summary>Asks where to save a file. Null when the user gives up.</summary>
    Task<string?> PickSavePathAsync(string fileName);

    /// <summary>Marks a file as one that came from somebody else, so that Windows checks it before opening.</summary>
    void MarkAsReceived(string path);
}

/// <summary>A linked account at work: the sync engine, or the demo.</summary>
public interface ISession : IMessaging, IAsyncDisposable
{
    /// <summary>For one reader. Completes when <see cref="RunAsync"/> returns.</summary>
    IAsyncEnumerable<SyncEvent> Events { get; }

    Task RunAsync(CancellationToken cancellation);

    void Reconnect();

    Task UnlinkAsync();
}

/// <summary>A code on the screen that waits for the phone.</summary>
/// <param name="Text">What the QR code says.</param>
/// <param name="ClaimAsync">Asks once. Null while the phone has not approved it.</param>
public sealed record ShownCode(string Text, DateTimeOffset ExpiresAt, Func<CancellationToken, Task<Account?>> ClaimAsync);

/// <summary>What makes sessions: the network, or the pretend one of the tests.</summary>
public interface ISessionSource
{
    ISession Open(Account account, Uri server);

    Task<ShownCode> OfferAsync(Uri server, string deviceName, CancellationToken cancellation);
}

/// <summary>The clipboard. Writing throws <see cref="ClipboardBusyException"/> when another program holds it.</summary>
public interface IClipboard : IClipboardBoard
{
    void SetText(string text);
}

public sealed class ClipboardBusyException : IOException;

public sealed record AppServices(
    Preferences Preferences,
    IAccountStore Accounts,
    ISessionSource Sessions,
    IPopup Popup,
    INotifications Notifications,
    IClipboard Clipboard,
    IDesktopShell Shell,
    Action<string, Exception> LogError,
    TimeProvider Time);

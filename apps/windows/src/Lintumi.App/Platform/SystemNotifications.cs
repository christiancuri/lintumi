using System.Diagnostics;
using Lintumi.Desktop.Localization;
using Lintumi.Desktop.Notifications;
using Microsoft.Windows.AppNotifications;

namespace Lintumi.App.Platform;

/// <summary>
/// The notifications of Windows, for an app without a package: it registers itself, under the path of its program, each time it
/// starts. A click comes to the copy that is running, or starts one.
/// </summary>
internal sealed class SystemNotifications(Strings strings) : INotifications
{
    private bool _isRegistered;

    /// <summary>The user did something with one, and what was written in its field. Comes on another thread.</summary>
    public event Action<NotificationAction, string>? Invoked;

    public NotificationAccess Access => !_isRegistered ? NotificationAccess.Unavailable
        : Try("access", () => AppNotificationManager.Default.Setting, AppNotificationSetting.Unsupported) switch
        {
            AppNotificationSetting.Enabled => NotificationAccess.Allowed,
            AppNotificationSetting.Unsupported => NotificationAccess.Unavailable,
            _ => NotificationAccess.Refused,
        };

    /// <summary>Once there is a model: the click that started the app comes right after.</summary>
    public void Start() => Try("register", () =>
    {
        if (AppNotificationManager.IsSupported())
        {
            // In this order, or Windows starts another copy for each click.
            AppNotificationManager.Default.NotificationInvoked += OnInvoked;
            AppNotificationManager.Default.Register("lintumi", new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "lintumi.ico")));
            _isRegistered = true;
        }
    });

    /// <summary>The app quits. The next click starts it again.</summary>
    public void Stop()
    {
        if (_isRegistered)
        {
            _isRegistered = false;
            Try("unregister", AppNotificationManager.Default.Unregister);
        }
    }

    /// <summary>The app is being uninstalled: its texts leave the notification center, and its name leaves Windows.</summary>
    public static void Uninstall()
    {
        Try("remove notifications", () => AppNotificationManager.Default.RemoveAllAsync().AsTask().Wait(TimeSpan.FromSeconds(3)));
        Try("unregister", AppNotificationManager.Default.UnregisterAll);
    }

    public void Show(TextNotification notification) => WhenRegistered("show", () => AppNotificationManager.Default.Show(
        new AppNotification(NotificationXml.Of(notification, strings)) { Group = notification.Group, Tag = notification.Tag }));

    public void Remove(string group, string tag) =>
        WhenRegistered("remove", () => Watch(AppNotificationManager.Default.RemoveByTagAndGroupAsync(tag, group).AsTask()));

    public void RemoveAll() => WhenRegistered("remove all", () => Watch(AppNotificationManager.Default.RemoveAllAsync().AsTask()));

    public async Task<IReadOnlyList<(string Group, string Tag)>> ShownAsync()
    {
        try
        {
            return _isRegistered ? [.. (await AppNotificationManager.Default.GetAllAsync()).Select(shown => (shown.Group, shown.Tag))] : [];
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Program.Log.Error("notifications: list", error);
            return [];
        }
    }

    public void OpenSystemSettings() =>
        Try("settings", () => Process.Start(new ProcessStartInfo("ms-settings:notifications") { UseShellExecute = true })?.Dispose());

    private void OnInvoked(AppNotificationManager sender, AppNotificationActivatedEventArgs args) => Invoked?.Invoke(
        NotificationAction.Parse(args.Argument), args.UserInput.TryGetValue(NotificationXml.ReplyField, out var words) ? words : "");

    private void WhenRegistered(string step, Action action)
    {
        if (_isRegistered)
        {
            Try(step, action);
        }
    }

    private static async void Watch(Task work)
    {
        try
        {
            await work;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Program.Log.Error("notifications: remove", error);
        }
    }

    private static void Try(string step, Action action) => Try(step, () =>
    {
        action();
        return true;
    }, false);

    private static T Try<T>(string step, Func<T> action, T otherwise)
    {
        try
        {
            return action();
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Program.Log.Error("notifications: " + step, error);
            return otherwise;
        }
    }
}

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using Lintumi.App.Main;
using Lintumi.App.Platform;
using Lintumi.App.Popup;
using Lintumi.App.Tray;
using Lintumi.Core;
using Lintumi.Desktop;
using Lintumi.Desktop.Localization;
using Lintumi.Desktop.Settings;
using Lintumi.Updates;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Windows.System.UserProfile;

namespace Lintumi.App;

/// <summary>Makes the models, the bird by the clock and the first window. It runs until the user quits.</summary>
[SuppressMessage("Reliability", "CA1001", Justification = "It lives as long as the process, and QuitAsync lets go of them.")]
public partial class App : Application
{
    private static App? _current;

    private readonly LaunchOptions _options;
    private readonly DispatcherQueue _queue = DispatcherQueue.GetForCurrentThread();
    private readonly SettingsFile _settings;
    private readonly Preferences _preferences;
    private AppModel? _model;
    private UpdatesModel? _updates;
    private IUpdateService? _updateService;
    private DesktopShell? _shell;
    private SystemMessages? _events;
    private SystemNotifications? _notifications;
    private TrayIcon? _tray;
    private PanelWindow? _panel;
    private InstanceLock? _lock;
    private bool _isQuitting;

    internal App(LaunchOptions options)
    {
        _options = options;
        _current = this;
        _settings = new SettingsFile(options.IsDemo ? null : Program.Paths.Settings);
        _preferences = new Preferences(_settings, new Strings([.. GlobalizationPreferences.Languages], CultureInfo.CurrentCulture), options.Server);
        if (options.Language is { } language)
        {
            _preferences.Language = language;
        }

        if (options.Theme is { } theme)
        {
            _preferences.Theme = theme;
        }

        // For the few words that come with the controls of Windows, such as Paste.
        Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = _preferences.Strings.LanguageTag;
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;
        UnhandledException += (_, e) => Program.ReportCrash(e.Exception);
        InitializeComponent();
    }

    /// <summary>Without the commit that the build appends.</summary>
    internal static string Version { get; } =
        typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    internal static AppModel Model => _current!._model!;

    internal static UpdatesModel Updates => _current!._updates!;

    internal static DesktopShell Shell => _current!._shell!;

    internal static IStartup Startup { get; } = new Startup();

    internal static PictureCache Pictures { get; } = new();

    /// <summary>The settings say how it goes.</summary>
    internal static void CheckForUpdates()
    {
        Model.ShowSettings(SettingsPane.General);
        _ = Updates.ReadyVersion is null ? Updates.CheckAsync() : Updates.RestartAsync();
    }

    internal static void Quit() => _ = _current?.QuitAsync();

    /// <summary>The user opened the app while it was running. Called on another thread.</summary>
    internal static void OnLaunchedAgain() => _current?._queue.TryEnqueue(() => _current._shell?.ShowMain());

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _events = new SystemMessages();
        _shell = new DesktopShell(_settings);
        _notifications = new SystemNotifications(_preferences.Strings);
#if DEBUG
        if (_options.IsDemo)
        {
            var demo = new Demo.DemoLauncher(_options, _preferences);
            Start(demo.Services(_shell, new PopupWindow(_preferences), _notifications, new SystemClipboard(_events.Handle)), new Desktop.Demo.DemoUpdates());
            _notifications.Start();
            _ = demo.ShowAsync(Model, () => _panel!.Present(_tray!.Place)).ContinueWith(
                task => Program.ReportCrash(task.Exception), CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
            return;
        }
#endif
        // Another copy in another session of the same user. Both would renew the same session, which the server takes for a theft.
        _lock = InstanceLock.TryAcquire(Path.Combine(Program.Paths.DataRoot, "instance.lock"));
        if (_lock is null)
        {
            Program.Log.Write("another copy is running");
            Exit();
            return;
        }

        var accounts = new AccountStore(new DpapiSecretStore(Path.Combine(Program.Paths.DataRoot, "account.bin")));
        var services = new AppServices(
            _preferences,
            accounts,
            new SyncSessions(accounts, Path.Combine(Program.Paths.DataRoot, "records"), Program.Log.Write),
            new PopupWindow(_preferences),
            _notifications,
            new SystemClipboard(_events.Handle),
            _shell,
            Program.Log.Error,
            TimeProvider.System);
        Start(services, new UpdateService(() => Task.FromResult(true), Quit, _options.UpdateFeed ?? UpdateFeed.DefaultUrl, Program.Log.Write));
        // First: the account asks at once what is still in the notification center.
        _notifications.Start();
        Model.Start();
        _updateService!.Start();
        if (!_options.IsBackground)
        {
            _shell.ShowMain();
        }
    }

    private void Start(AppServices services, IUpdateService updates)
    {
        _model = new AppModel(services);
        _updateService = updates;
        _updates = new UpdatesModel(updates, _preferences, Version);
        _model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AppModel.Phase))
            {
                Pictures.Clear(); // They belong to an account.
            }
        };
        _notifications!.Invoked += (action, words) => _queue.TryEnqueue(() => _ = _model.ActAsync(action, words));
        _ = new ConfirmationDialog(_model, _shell!);
        _panel = new PanelWindow();
        _tray = new TrayIcon(_events!);
        _tray.Clicked += () => _panel.Toggle(_tray.Place);
        _tray.MenuRequested += (x, y) => TrayMenu.Show(_events!.Handle, x, y, _model, _updates, CheckForUpdates, Quit);
        _events!.Resumed += _model.Wake;
        _events.Ending += _model.ClearCode;
    }

    private async Task QuitAsync()
    {
        if (_isQuitting)
        {
            return;
        }

        _isQuitting = true;
        // It waits for this process to end. When it cannot start, the settings say so and the app goes on.
        if (!_updateService!.ApplyOnExit() && _updateService.IsRestarting)
        {
            _updateService.CancelRestart();
            _isQuitting = false;
            return;
        }

        // From here on an update may be waiting for this process: nothing may keep it from ending.
        try
        {
            LetGo(_shell!.SavePlacement);
            LetGo(_tray!.Dispose);
            LetGo(_notifications!.Stop);
            await _model!.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (Exception error)
        {
            Program.Log.Error("quit", error);
        }
        finally
        {
            LetGo(_updates!.Dispose);
            LetGo(_model!.Dispose);
            LetGo(_events!.Dispose);
            LetGo(() => _lock?.Dispose());
            Exit();
        }
    }

    private static void LetGo(Action step)
    {
        try
        {
            step();
        }
        catch (Exception error)
        {
            Program.Log.Error("quit", error);
        }
    }
}

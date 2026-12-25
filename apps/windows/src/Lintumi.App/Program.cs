using System.Security.Cryptography;
using System.Text;
using Lintumi.App.Platform;
using Lintumi.Desktop;
using Lintumi.Desktop.Diagnostics;
using Lintumi.Updates;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

namespace Lintumi.App;

/// <summary>
/// Entry point. One copy for each user and data folder: a second launch asks the first to show its window, and ends.
/// </summary>
public static class Program
{
    /// <summary>AppInstance keys are per user, so two people on one PC each get their own copy.</summary>
    private const string InstanceKey = "com.lintumi.windows";

    internal static AppPaths Paths { get; private set; } = AppPaths.ForCurrentUser();

    internal static AppLog Log { get; private set; } = new(Paths.Logs);

    [STAThread]
    private static int Main(string[] args)
    {
        // First: started by the installer, the process ends here.
        InstallHooks.Build().OnBeforeUninstallFastCallback(_ =>
        {
            new Startup().Turn(false);
            SystemNotifications.Uninstall();
        }).Run();
        var options = LaunchOptions.Parse(args);
        if (options.DataDirectory is { } data)
        {
            Paths = new AppPaths(data);
            Log = new AppLog(Paths.Logs);
        }

        AppDomain.CurrentDomain.UnhandledException += (_, e) => ReportCrash(e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error("unobserved", e.Exception.GetBaseException());
            e.SetObserved();
        };
        WinRT.ComWrappersSupport.InitializeComWrappers();
        if (!BecomeTheInstance(options))
        {
            return 0;
        }

        Application.Start(callback =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new App(options);
            GC.KeepAlive(callback);
        });
        return 0;
    }

    internal static void ReportCrash(Exception? error)
    {
        if (error is not null)
        {
            Log.Crash(error, App.Version);
        }
    }

    private static bool BecomeTheInstance(LaunchOptions options)
    {
        var instance = AppInstance.FindOrRegisterForKey(Key(options));
        if (instance.IsCurrent)
        {
            instance.Activated += (_, _) => App.OnLaunchedAgain();
            return true;
        }

        // Windows starting it in the background is no reason to open a window.
        if (!options.IsBackground)
        {
            // Only the running copy may take the foreground for this launch.
            _ = Native.AllowSetForegroundWindow(instance.ProcessId);
            var activation = AppInstance.GetCurrent().GetActivatedEventArgs();
            // Not on this thread: waiting here would block the COM call it needs.
            Task.Run(() => instance.RedirectActivationToAsync(activation).AsTask()).Wait();
        }

        return false;
    }

    /// <summary>A test with its own data folder runs beside the user's app, and so does the demo.</summary>
    private static string Key(LaunchOptions options)
    {
        var suffix = options.IsDemo ? "demo" : options.DataDirectory is { } data
            ? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(data.ToUpperInvariant())))[..16]
            : null;
        return suffix is null ? InstanceKey : InstanceKey + "." + suffix;
    }
}

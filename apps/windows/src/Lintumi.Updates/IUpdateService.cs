namespace Lintumi.Updates;

/// <summary>Automatic updates as the app's screens see them. Members are safe to call from any thread.</summary>
public interface IUpdateService : IDisposable
{
    /// <summary>The installed version; null in a development build.</summary>
    string? CurrentVersion { get; }

    UpdateStatus Status { get; }

    /// <summary>Raised on the synchronization context the service was created on (the UI thread).</summary>
    event EventHandler? StatusChanged;

    /// <summary>The scheduled checks (30 seconds after <see cref="Start"/>, then hourly). A manual check always works.</summary>
    bool AutomaticChecks { get; set; }

    /// <summary>Starts the schedule. Call once, when the main window is up.</summary>
    void Start();

    /// <summary>Checks now and downloads a newer version. Never throws: the result is in <see cref="Status"/>.</summary>
    Task CheckAsync();

    /// <summary>
    /// "Update to x.y.z": gets ready to close and asks the app to exit. Nothing is installed yet: the exit does that with
    /// <see cref="ApplyOnExit"/>, or gives it up with <see cref="CancelRestart"/>. Returns false, with the reason in
    /// <see cref="Status"/>, when the app cannot close now.
    /// </summary>
    Task<bool> RestartToUpdateAsync();

    /// <summary>The exit that is under way is one of <see cref="RestartToUpdateAsync"/>.</summary>
    bool IsRestarting { get; }

    /// <summary>
    /// Starts the updater, which waits for this process to end, installs a ready update and, after "Update to x.y.z", opens
    /// the new version. Call it at the point of no return: with nothing left that can keep the
    /// app open. Returns false when there was nothing to install or the updater did not start. Not for a Windows sign-out or
    /// shutdown: the updater would be killed half way, and the update is still ready at the next launch.
    /// </summary>
    bool ApplyOnExit();

    /// <summary>The app stays open after all. The update stays ready.</summary>
    void CancelRestart();
}

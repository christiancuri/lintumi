using Lintumi.Desktop.Localization;
using Lintumi.Desktop.Settings;
using Lintumi.Desktop.ViewModels;
using Lintumi.Updates;

namespace Lintumi.Desktop;

/// <summary>What the settings, the tray menu and the panel say about updates.</summary>
public sealed class UpdatesModel : ObservableObject, IDisposable
{
    private readonly IUpdateService _service;
    private readonly Preferences _preferences;

    /// <param name="version">The program's own version, for a build that the installer did not put there.</param>
    public UpdatesModel(IUpdateService service, Preferences preferences, string version)
    {
        _service = service;
        _preferences = preferences;
        Version = service.CurrentVersion ?? version;
        service.AutomaticChecks = preferences.ChecksForUpdates;
        service.StatusChanged += OnStatusChanged;
    }

    public string Version { get; }

    /// <summary>False in a build that was not installed: there is nothing to update, and nothing about it is shown.</summary>
    public bool IsAvailable => _service.Status.Phase != UpdatePhase.Unavailable;

    /// <summary>Checking or downloading.</summary>
    public bool IsWorking => _service.Status.Phase is UpdatePhase.Checking or UpdatePhase.Downloading;

    /// <summary>The version that waits for a restart.</summary>
    public string? ReadyVersion => _service.Status is { Phase: UpdatePhase.ReadyToRestart, Version: { } version } ? version : null;

    public string StatusText
    {
        get
        {
            var status = _service.Status;
            return status.Phase switch
            {
                UpdatePhase.Checking => T["Checking for updates"],
                UpdatePhase.UpToDate => T["lintumi is up to date"],
                UpdatePhase.Downloading => T.Format("Downloading version {0}: {1}%", status.Version ?? "", status.Progress),
                UpdatePhase.ReadyToRestart when status.Failure != UpdateFailure.None => T["The update could not be installed. Try again."],
                UpdatePhase.ReadyToRestart => T.Format("Version {0} is ready to install", status.Version ?? ""),
                UpdatePhase.Failed when status.Failure == UpdateFailure.CheckFailed => T["Could not check for updates. Try again later."],
                UpdatePhase.Failed => T["Could not download the update. Try again later."],
                _ => T.Format("Version {0}", Version),
            };
        }
    }

    public bool AutomaticChecks
    {
        get => _preferences.ChecksForUpdates;
        set
        {
            _preferences.ChecksForUpdates = value;
            _service.AutomaticChecks = value;
            Raise();
        }
    }

    private Strings T => _preferences.Strings;

    /// <summary>A click on "Check for updates": checks, or installs what is ready.</summary>
    public Task CheckAsync() => _service.CheckAsync();

    public Task RestartAsync() => _service.RestartToUpdateAsync();

    public void Dispose()
    {
        _service.StatusChanged -= OnStatusChanged;
        _service.Dispose();
    }

    private void OnStatusChanged(object? sender, EventArgs e) => Raise(string.Empty);
}

using System.Globalization;
using Lintumi.Desktop.Localization;
using Lintumi.Desktop.Settings;
using Lintumi.Updates;

namespace Lintumi.Desktop.Tests;

public sealed class UpdatesModelTests : IDisposable
{
    private readonly FakeUpdates _service = new();
    private readonly Preferences _preferences = new(new SettingsFile(null), new Strings(["en-US"], CultureInfo.GetCultureInfo("en-US")));

    public void Dispose() => _service.Dispose();

    [Theory]
    [InlineData(UpdatePhase.Idle, UpdateFailure.None, "Version 0.2.0")]
    [InlineData(UpdatePhase.Checking, UpdateFailure.None, "Checking for updates")]
    [InlineData(UpdatePhase.UpToDate, UpdateFailure.None, "lintumi is up to date")]
    [InlineData(UpdatePhase.Downloading, UpdateFailure.None, "Downloading version 0.3.0: 40%")]
    [InlineData(UpdatePhase.ReadyToRestart, UpdateFailure.None, "Version 0.3.0 is ready to install")]
    [InlineData(UpdatePhase.ReadyToRestart, UpdateFailure.InstallFailed, "The update could not be installed. Try again.")]
    [InlineData(UpdatePhase.Failed, UpdateFailure.CheckFailed, "Could not check for updates. Try again later.")]
    [InlineData(UpdatePhase.Failed, UpdateFailure.PackageDamaged, "Could not download the update. Try again later.")]
    public void Says_how_it_goes(UpdatePhase phase, UpdateFailure failure, string expected)
    {
        using var model = new UpdatesModel(_service, _preferences, "0.2.0");
        _service.Become(new UpdateStatus { Phase = phase, Failure = failure, Version = "0.3.0", Progress = 40 });
        Assert.Equal(expected, model.StatusText);
        Assert.Equal(phase == UpdatePhase.ReadyToRestart ? "0.3.0" : null, model.ReadyVersion);
    }

    [Fact]
    public void Is_not_there_in_a_build_that_was_not_installed()
    {
        using var model = new UpdatesModel(_service, _preferences, "0.2.0");
        _service.Become(new UpdateStatus { Phase = UpdatePhase.Unavailable });
        Assert.False(model.IsAvailable);
    }

    [Fact]
    public void The_switch_reaches_the_service_and_the_file()
    {
        using var model = new UpdatesModel(_service, _preferences, "0.2.0");
        Assert.True(_service.AutomaticChecks);
        model.AutomaticChecks = false;
        Assert.False(_service.AutomaticChecks);
        Assert.False(_preferences.ChecksForUpdates);
    }

    private sealed class FakeUpdates : IUpdateService
    {
        public event EventHandler? StatusChanged;

        public string? CurrentVersion => null;

        public UpdateStatus Status { get; private set; } = new() { Phase = UpdatePhase.Idle };

        public bool AutomaticChecks { get; set; }

        public bool IsRestarting => false;

        public void Become(UpdateStatus status)
        {
            Status = status;
            StatusChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Start()
        {
        }

        public Task CheckAsync() => Task.CompletedTask;

        public Task<bool> RestartToUpdateAsync() => Task.FromResult(true);

        public void CancelRestart()
        {
        }

        public bool ApplyOnExit() => false;

        public void Dispose()
        {
        }
    }
}

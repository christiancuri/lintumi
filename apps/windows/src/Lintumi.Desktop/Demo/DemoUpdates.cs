using Lintumi.Updates;

namespace Lintumi.Desktop.Demo;

/// <summary>Always up to date.</summary>
public sealed class DemoUpdates : IUpdateService
{
    public event EventHandler? StatusChanged;

    public string? CurrentVersion => null;

    public UpdateStatus Status { get; } = new() { Phase = UpdatePhase.UpToDate };

    public bool AutomaticChecks { get; set; }

    public bool IsRestarting => false;

    public void Start()
    {
    }

    public Task CheckAsync()
    {
        StatusChanged?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    public Task<bool> RestartToUpdateAsync() => Task.FromResult(false);

    public void CancelRestart()
    {
    }

    public bool ApplyOnExit() => false;

    public void Dispose()
    {
    }
}

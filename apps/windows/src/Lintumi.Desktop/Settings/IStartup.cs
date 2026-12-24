namespace Lintumi.Desktop.Settings;

/// <summary>Opening the app when the user signs in to Windows.</summary>
public interface IStartup
{
    bool IsOn { get; }

    /// <summary>Windows has its own switch, in Task Manager and in Settings, and it wins over ours.</summary>
    bool IsBlocked { get; }

    void Turn(bool isOn);

    void OpenWindowsSettings();
}

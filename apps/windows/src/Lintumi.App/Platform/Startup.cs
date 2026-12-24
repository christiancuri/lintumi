using System.Diagnostics;
using Lintumi.Desktop.Settings;
using Microsoft.Win32;

namespace Lintumi.App.Platform;

/// <summary>The Run key of the user. Windows keeps its own switch for each entry beside it.</summary>
internal sealed class Startup : IStartup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string SwitchKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string Name = "lintumi";

    public bool IsOn
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(Name) is string;
        }
    }

    /// <summary>An odd first byte means that the user turned the entry off in Windows.</summary>
    public bool IsBlocked
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(SwitchKey);
            return IsOn && key?.GetValue(Name) is byte[] { Length: > 0 } state && state[0] % 2 == 1;
        }
    }

    public void Turn(bool isOn)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (isOn)
        {
            key.SetValue(Name, $"\"{Environment.ProcessPath}\" --background");
        }
        else
        {
            key.DeleteValue(Name, throwOnMissingValue: false);
        }
    }

    public void OpenWindowsSettings() =>
        Process.Start(new ProcessStartInfo("ms-settings:startupapps") { UseShellExecute = true })?.Dispose();
}

using System.Runtime.InteropServices;
using Lintumi.App.Platform;
using Lintumi.Core;
using Microsoft.Win32;

namespace Lintumi.App.Tray;

/// <summary>The bird by the clock.</summary>
internal sealed class TrayIcon : IDisposable
{
    private const uint Id = 1;
    private const uint Callback = Native.WmUser + 100;
    private const string ColorsKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private readonly SystemMessages _events;
    private readonly uint _taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
    private nint _icon;

    public TrayIcon(SystemMessages events)
    {
        _events = events;
        events.Received += OnMessage;
        Add();
    }

    /// <summary>A click, or Enter with the keyboard on it.</summary>
    public event Action? Clicked;

    /// <summary>The right button or the menu key, with where to open the menu.</summary>
    public event Action<int, int>? MenuRequested;

    /// <summary>Where it is, in pixels. Null when Windows does not say.</summary>
    public ScreenRect? Place
    {
        get
        {
            var id = new Native.TrayId { Size = Marshal.SizeOf<Native.TrayId>(), Window = _events.Handle, Id = Id };
            return Native.Shell_NotifyIconGetRect(in id, out var place) == 0
                ? new ScreenRect(place.Left, place.Top, place.Right - place.Left, place.Bottom - place.Top)
                : null;
        }
    }

    public void Dispose()
    {
        _events.Received -= OnMessage;
        var data = Data(0);
        _ = Native.ShellNotifyIcon(Native.TrayDelete, ref data);
        _ = Native.DestroyIcon(_icon);
    }

    private void Add()
    {
        LoadIcon();
        var data = Data(Native.TrayMessageFlag | Native.TrayIconFlag | Native.TrayTipFlag | Native.TrayShowTipFlag);
        // False at sign-in, before there is a taskbar: TaskbarCreated comes later.
        if (Native.ShellNotifyIcon(Native.TrayAdd, ref data))
        {
            _ = Native.ShellNotifyIcon(Native.TraySetVersion, ref data);
        }
    }

    private void Refresh()
    {
        LoadIcon();
        var data = Data(Native.TrayIconFlag);
        _ = Native.ShellNotifyIcon(Native.TrayModify, ref data);
    }

    private Native.TrayData Data(uint flags) => new()
    {
        Size = Marshal.SizeOf<Native.TrayData>(),
        Window = _events.Handle,
        Id = Id,
        Flags = flags,
        Message = Callback,
        Icon = _icon,
        Tip = "lintumi",
        Info = "",
        InfoTitle = "",
        Version = Native.TrayVersion,
    };

    /// <summary>White on a dark taskbar and dark on a light one, at the size of the screen.</summary>
    private void LoadIcon()
    {
        using var colors = Registry.CurrentUser.OpenSubKey(ColorsKey);
        var file = colors?.GetValue("SystemUsesLightTheme") is 1 ? "tray-light.ico" : "tray-dark.ico";
        var side = Native.GetSystemMetricsForDpi(Native.SmallIconWidth, Native.GetDpiForWindow(_events.Handle));
        var old = _icon;
        _icon = Native.LoadImage(0, Path.Combine(AppContext.BaseDirectory, "Assets", file), Native.ImageIcon, side, side, Native.LoadFromFile);
        if (old != 0)
        {
            _ = Native.DestroyIcon(old);
        }
    }

    private void OnMessage(uint message, nint wParam, nint lParam)
    {
        if (message == _taskbarCreated)
        {
            Add(); // Explorer started again, without any icon.
        }
        else if (message is Native.WmDisplayChange || (message == Native.WmSettingChange && Marshal.PtrToStringUni(lParam) == "ImmersiveColorSet"))
        {
            Refresh();
        }
        else if (message == Callback)
        {
            switch ((uint)(lParam & 0xFFFF))
            {
                case Native.TraySelect or Native.TrayKeySelect:
                    Clicked?.Invoke();
                    break;
                case Native.WmContextMenu:
                    MenuRequested?.Invoke((short)(wParam & 0xFFFF), (short)((wParam >> 16) & 0xFFFF));
                    break;
            }
        }
    }
}

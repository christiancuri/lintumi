using System.Runtime.InteropServices;

namespace Lintumi.App.Platform;

/// <summary>The Win32 calls the app needs, with the constants they take.</summary>
internal static partial class Native
{
    public const uint WmEndSession = 0x0016;
    public const uint WmSettingChange = 0x001A;
    public const uint WmMouseActivate = 0x0021;
    public const uint WmContextMenu = 0x007B;
    public const uint WmDisplayChange = 0x007E;
    public const uint WmSizeFrame = 0x0083;
    public const uint WmPaintFrame = 0x0085;
    public const uint WmActivateFrame = 0x0086;
    public const uint WmPowerBroadcast = 0x0218;
    public const uint WmUser = 0x0400;
    public const uint WmNull = 0;
    public const nint ResumedByItself = 0x12;
    public const nint DoNotActivate = 3;

    public const int ExtendedStyle = -20;
    public const nint ExNoActivate = 0x08000000;
    public const nint ExToolWindow = 0x00000080;
    public const nint ExTopmost = 0x00000008;
    public const nint ExAppWindow = 0x00040000;

    public const uint HiddenFromCapture = 0x11;
    public const int CornerPreference = 33;
    public const int RoundCorners = 2;

    private const uint PopupStyle = 0x80000000;

    public delegate nint WindowProcedure(nint window, uint message, nint wParam, nint lParam, nuint id, nuint data);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool AllowSetForegroundWindow(uint processId);

    /// <summary>Returns at once. Silent when the file is missing, and at the volume of the system's own sounds.</summary>
    public static void PlaySoundFile(string path) => PlaySound(path, 0, 0x0001 | 0x0002 | 0x20000 | 0x200000); // Async, no default, file, system.

    [LibraryImport("winmm.dll", EntryPoint = "PlaySoundW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PlaySound(string sound, nint module, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    public static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    public static partial uint GetDpiForWindow(nint window);

    [LibraryImport("user32.dll")]
    public static partial nint MonitorFromWindow(nint window, uint fallback);

    [LibraryImport("user32.dll")]
    public static partial nint MonitorFromPoint(Point point, uint fallback);

    [LibraryImport("shcore.dll")]
    public static partial int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);

    [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    public static partial nint GetWindowLong(nint window, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    public static partial nint SetWindowLong(nint window, int index, nint value);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetWindowDisplayAffinity(nint window, uint affinity);

    [LibraryImport("dwmapi.dll")]
    public static partial int DwmSetWindowAttribute(nint window, int attribute, in int value, int size);

    [LibraryImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetWindowSubclass(nint window, WindowProcedure procedure, nuint id, nuint data);

    [LibraryImport("comctl32.dll")]
    public static partial nint DefSubclassProc(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial uint RegisterWindowMessage(string name);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool PostMessage(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyWindow(nint window);

    /// <summary>A top-level window that is never shown. It gets the messages that Windows sends to every program.</summary>
    public static nint CreateHiddenWindow()
    {
        var window = CreateWindowEx((uint)ExToolWindow, "Static", "lintumi", PopupStyle, 0, 0, 0, 0, 0, 0, 0, 0);
        return window != 0 ? window : throw new System.ComponentModel.Win32Exception();
    }

    /// <summary>The screen of a point or a window: its work area in pixels, and its scale.</summary>
    public static (Core.ScreenRect Area, double Scale) Screen(nint monitor)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        _ = GetMonitorInfo(monitor, ref info);
        var scale = GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1;
        var work = info.Work;
        return (new Core.ScreenRect(work.Left, work.Top, work.Right - work.Left, work.Bottom - work.Top), scale);
    }

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial nint CreateWindowEx(
        uint extendedStyle, string className, string? title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
    }
}

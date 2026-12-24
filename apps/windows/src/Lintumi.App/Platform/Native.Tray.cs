using System.Runtime.InteropServices;

namespace Lintumi.App.Platform;

// The icon by the clock and its menu.
internal static partial class Native
{
    public const uint TrayAdd = 0;
    public const uint TrayModify = 1;
    public const uint TrayDelete = 2;
    public const uint TraySetVersion = 4;
    public const uint TrayMessageFlag = 0x01;
    public const uint TrayIconFlag = 0x02;
    public const uint TrayTipFlag = 0x04;
    public const uint TrayShowTipFlag = 0x80;
    public const uint TrayVersion = 4;
    public const uint TraySelect = WmUser;
    public const uint TrayKeySelect = WmUser + 1;

    public const int SmallIconWidth = 49;
    public const uint LoadFromFile = 0x10;
    public const uint ImageIcon = 1;

    public const uint MenuSeparator = 0x800;
    public const uint MenuReturnsCommand = 0x100;
    public const uint MenuRightButton = 0x2;

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool ShellNotifyIcon(uint message, ref TrayData data);

    [LibraryImport("shell32.dll")]
    public static partial int Shell_NotifyIconGetRect(in TrayId id, out Rect place);

    [LibraryImport("user32.dll")]
    public static partial int GetSystemMetricsForDpi(int index, uint dpi);

    [LibraryImport("user32.dll", EntryPoint = "LoadImageW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint LoadImage(nint instance, string name, uint type, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyIcon(nint icon);

    [LibraryImport("user32.dll")]
    public static partial nint CreatePopupMenu();

    [LibraryImport("user32.dll", EntryPoint = "AppendMenuW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool AppendMenu(nint menu, uint flags, nuint id, string? text);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool SetMenuDefaultItem(nint menu, uint item, uint byPosition);

    [LibraryImport("user32.dll")]
    public static partial int TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint window, nint area);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyMenu(nint menu);

    [StructLayout(LayoutKind.Sequential)]
    public struct TrayId
    {
        public int Size;
        public nint Window;
        public uint Id;
        public Guid Guid;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct TrayData
    {
        public int Size;
        public nint Window;
        public uint Id;
        public uint Flags;
        public uint Message;
        public nint Icon;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Tip;

        public uint State;
        public uint StateMask;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Info;

        public uint Version;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string InfoTitle;

        public uint InfoFlags;
        public Guid Guid;
        public nint BalloonIcon;
    }
}

using System.Runtime.InteropServices;

namespace Lintumi.App.Platform;

internal static partial class Native
{
    public const uint UnicodeText = 13;

    private const uint Movable = 0x2;

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool OpenClipboard(nint owner);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool CloseClipboard();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool EmptyClipboard();

    [LibraryImport("user32.dll")]
    public static partial uint GetClipboardSequenceNumber();

    [LibraryImport("user32.dll", EntryPoint = "RegisterClipboardFormatW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial uint RegisterClipboardFormat(string name);

    /// <summary>Puts bytes on the open clipboard, which then owns the memory. False when Windows does not take them.</summary>
    public static bool SetClipboardBytes(uint format, ReadOnlySpan<byte> bytes)
    {
        var memory = GlobalAlloc(Movable, (nuint)bytes.Length);
        if (memory == 0)
        {
            return false;
        }

        var target = GlobalLock(memory);
        if (target != 0)
        {
            unsafe
            {
                bytes.CopyTo(new Span<byte>((void*)target, bytes.Length));
            }

            _ = GlobalUnlock(memory);
            if (SetClipboardData(format, memory) != 0)
            {
                return true;
            }
        }

        _ = GlobalFree(memory);
        return false;
    }

    [LibraryImport("user32.dll")]
    private static partial nint SetClipboardData(uint format, nint memory);

    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalAlloc(uint flags, nuint size);

    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalLock(nint memory);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalUnlock(nint memory);

    [LibraryImport("kernel32.dll")]
    private static partial nint GlobalFree(nint memory);
}

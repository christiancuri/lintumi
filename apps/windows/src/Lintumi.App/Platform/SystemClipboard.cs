using System.Runtime.InteropServices;
using Lintumi.Desktop;

namespace Lintumi.App.Platform;

/// <param name="window">The window that owns what is copied.</param>
internal sealed class SystemClipboard(nint window) : IClipboard
{
    private const int Attempts = 10;

    /// <summary>Clipboard managers leave alone what has this format.</summary>
    private static readonly uint NoMonitors = Native.RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
    private static readonly uint InHistory = Native.RegisterClipboardFormat("CanIncludeInClipboardHistory");
    private static readonly uint InCloud = Native.RegisterClipboardFormat("CanUploadToCloudClipboard");

    public long ChangeCount => Native.GetClipboardSequenceNumber();

    public void SetText(string text) => Set(text, isSecret: false);

    public void SetSecret(string text) => Set(text, isSecret: true);

    public bool TryClear(long changeCount)
    {
        if (ChangeCount != changeCount)
        {
            return true; // Something else is there now.
        }

        if (!Native.OpenClipboard(window))
        {
            return false;
        }

        try
        {
            // Nobody else can change it any more. Somebody may have, just before.
            return ChangeCount != changeCount || Native.EmptyClipboard();
        }
        finally
        {
            _ = Native.CloseClipboard();
        }
    }

    private void Set(string text, bool isSecret)
    {
        Open();
        var isDone = false;
        try
        {
            // The marks go first: without one of them, the code does not go at all.
            isDone = Native.EmptyClipboard()
                && (!isSecret || (Native.SetClipboardBytes(NoMonitors, new byte[4])
                    && Native.SetClipboardBytes(InHistory, new byte[4]) && Native.SetClipboardBytes(InCloud, new byte[4])))
                && Native.SetClipboardBytes(Native.UnicodeText, MemoryMarshal.AsBytes((text + '\0').AsSpan()));
        }
        finally
        {
            _ = Native.CloseClipboard();
        }

        if (!isDone)
        {
            throw new ClipboardBusyException();
        }
    }

    /// <summary>Another program may hold it for a moment.</summary>
    private void Open()
    {
        for (var attempt = 1; !Native.OpenClipboard(window); attempt++)
        {
            if (attempt == Attempts)
            {
                throw new ClipboardBusyException();
            }

            Thread.Sleep(15);
        }
    }
}

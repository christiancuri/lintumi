using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Lintumi.App.Platform;

/// <summary>A window that is never shown and hears what Windows tells every program.</summary>
internal sealed class SystemMessages : IDisposable
{
    private readonly Native.WindowProcedure _procedure;

    public SystemMessages()
    {
        Handle = Native.CreateHiddenWindow();
        _procedure = OnMessage; // Kept: Windows holds only the pointer.
        if (!Native.SetWindowSubclass(Handle, _procedure, 1, 0))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    /// <summary>Every message, before Windows handles it.</summary>
    public event Action<uint, nint, nint>? Received;

    /// <summary>The PC is awake again.</summary>
    public event Action? Resumed;

    /// <summary>The user is signing out, or the PC is going down. The process ends right after.</summary>
    public event Action? Ending;

    public nint Handle { get; }

    public void Dispose() => _ = Native.DestroyWindow(Handle);

    private nint OnMessage(nint window, uint message, nint wParam, nint lParam, nuint id, nuint data)
    {
        try
        {
            if (message == Native.WmPowerBroadcast && wParam == Native.ResumedByItself)
            {
                Resumed?.Invoke();
            }
            else if (message == Native.WmEndSession && wParam != 0)
            {
                Ending?.Invoke();
            }

            Received?.Invoke(message, wParam, lParam);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Program.Log.Error("window message", error); // It must not cross into Windows.
        }

        return Native.DefSubclassProc(window, message, wParam, lParam);
    }
}

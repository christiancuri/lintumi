using System.ComponentModel;
using System.Runtime.InteropServices;
using Lintumi.App.Platform;
using Lintumi.Desktop.Settings;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.Graphics;

namespace Lintumi.App;

/// <summary>A small window over the others, without a frame: the card with a code and the panel of the bird.</summary>
internal sealed class FloatingFrame
{
    private readonly Window _window;
    private readonly nint _handle;
    private readonly bool _takesFocus;
    private readonly Native.WindowProcedure _procedure;
    private nint _active;

    /// <param name="takesFocus">False for a window that is clicked without becoming the active one.</param>
    public FloatingFrame(Window window, FrameworkElement root, Preferences preferences, bool takesFocus)
    {
        (_window, _takesFocus) = (window, takesFocus);
        _handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
        var presenter = OverlappedPresenter.CreateForToolWindow();
        presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
        (presenter.IsResizable, presenter.IsAlwaysOnTop) = (false, true);
        window.AppWindow.SetPresenter(presenter);
        window.AppWindow.IsShownInSwitchers = false;

        // Windows 10 has square windows, and ignores this.
        var corners = Native.RoundCorners;
        _ = Native.DwmSetWindowAttribute(_handle, Native.CornerPreference, in corners, sizeof(int));
        var style = Native.GetWindowLong(_handle, Native.ExtendedStyle) & ~Native.ExAppWindow;
        style |= Native.ExToolWindow | Native.ExTopmost | (takesFocus ? 0 : Native.ExNoActivate);
        _ = Native.SetWindowLong(_handle, Native.ExtendedStyle, style);
        _procedure = OnMessage; // Kept: Windows holds only the pointer.
        if (!Native.SetWindowSubclass(_handle, _procedure, 1, 0))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        if (!takesFocus)
        {
            // XAML takes the focus with every click, whatever the style of the window says. It goes back when the click is over:
            // any sooner and the button would not get it.
            root.PointerEntered += (_, _) => RememberActive();
            root.PointerExited += (_, _) => GiveFocusBack();
            PointerEventHandler released = (_, _) => root.DispatcherQueue.TryEnqueue(GiveFocusBack);
            root.AddHandler(UIElement.PointerReleasedEvent, released, handledEventsToo: true);
        }

        root.RequestedTheme = WindowFrame.ThemeOf(preferences.Theme);
        preferences.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Preferences.Theme))
            {
                root.RequestedTheme = WindowFrame.ThemeOf(preferences.Theme);
            }
        };
    }

    /// <summary>Calls, recordings and screenshots do not get it.</summary>
    public bool HidesFromCapture
    {
        set => _ = Native.SetWindowDisplayAffinity(_handle, value ? Native.HiddenFromCapture : 0);
    }

    public nint Handle => _handle;

    /// <summary>In pixels. Twice, because the first time it may land on a screen with another scale and be resized for it.</summary>
    public void Place(double x, double y, double width, double height)
    {
        var bounds = new RectInt32((int)x, (int)y, (int)width, (int)height);
        _window.AppWindow.MoveAndResize(bounds);
        if (_window.AppWindow.Size.Width != bounds.Width || _window.AppWindow.Size.Height != bounds.Height)
        {
            _window.AppWindow.MoveAndResize(bounds);
        }
    }

    /// <summary>On top, while the focus stays where it is.</summary>
    public void ShowQuietly()
    {
        RememberActive();
        _window.AppWindow.Show(activateWindow: false);
        _window.AppWindow.MoveInZOrderAtTop();
    }

    private void RememberActive()
    {
        if (Native.GetForegroundWindow() is var active && active != _handle)
        {
            _active = active;
        }
    }

    private void GiveFocusBack()
    {
        if (_active != 0 && Native.GetForegroundWindow() == _handle)
        {
            _ = Native.SetForegroundWindow(_active);
        }
    }

    private nint OnMessage(nint window, uint message, nint wParam, nint lParam, nuint id, nuint data) => message switch
    {
        Native.WmMouseActivate when !_takesFocus => Native.DoNotActivate,
        // The content goes to the very edge: without this, Windows draws the raised frame of a tool window.
        Native.WmSizeFrame when wParam != 0 => 0,
        Native.WmPaintFrame => 0,
        Native.WmActivateFrame => Native.DefSubclassProc(window, message, wParam, -1),
        _ => Native.DefSubclassProc(window, message, wParam, lParam),
    };
}

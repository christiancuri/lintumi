using System.ComponentModel;
using Lintumi.App.Platform;
using Lintumi.Core;
using Lintumi.Desktop.Settings;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;
using Colors = Microsoft.UI.Colors;

namespace Lintumi.App;

/// <summary>What the main window and the settings share: our own title strip, the theme, the size and the place.</summary>
internal sealed class WindowFrame
{
    private readonly Window _window;
    private readonly FrameworkElement _root;
    private readonly double _minimumWidth;
    private readonly double _minimumHeight;
    private ScreenRect _bounds;
    private bool _isAlwaysDark;

    public WindowFrame(Window window, FrameworkElement root, FrameworkElement strip, TextBlock title, double minimumWidth, double minimumHeight)
    {
        (_window, _root, _minimumWidth, _minimumHeight) = (window, root, minimumWidth, minimumHeight);
        Handle = WinRT.Interop.WindowNative.GetWindowHandle(window);
        window.ExtendsContentIntoTitleBar = true;
        window.SetTitleBar(strip);
        window.AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "lintumi.ico"));
        window.AppWindow.TitleBar.ButtonBackgroundColor = Colors.Transparent;
        window.AppWindow.TitleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        window.Activated += (_, e) => title.Opacity = e.WindowActivationState == WindowActivationState.Deactivated ? 0.6 : 1;
        window.AppWindow.Changed += (_, e) =>
        {
            if ((e.DidSizeChange || e.DidPositionChange) && Presenter.State == OverlappedPresenterState.Restored)
            {
                Remember();
            }
        };
        var preferences = App.Model.Preferences;
        PropertyChangedEventHandler follow = (_, e) =>
        {
            if (e.PropertyName == nameof(Preferences.Theme))
            {
                ApplyTheme();
            }
        };
        preferences.PropertyChanged += follow;
        window.Closed += (_, _) => preferences.PropertyChanged -= follow;
        ApplyTheme();
        root.Loaded += (_, _) => root.XamlRoot.Changed += (_, _) => SetMinimumSize(); // Another scale.
    }

    public nint Handle { get; }

    /// <summary>The page to link is teal in both themes, with white window buttons.</summary>
    public bool IsAlwaysDark
    {
        set
        {
            _isAlwaysDark = value;
            ApplyTheme();
        }
    }

    public WindowPlacement Placement => new(_bounds, Presenter.State == OverlappedPresenterState.Maximized);

    private OverlappedPresenter Presenter => (OverlappedPresenter)_window.AppWindow.Presenter;

    /// <param name="stored">Where it was. Null puts it in the middle of the main screen.</param>
    /// <param name="width">Of the first time, in units of the design.</param>
    public void Place(WindowPlacement? stored, double width, double height)
    {
        if (stored is not null)
        {
            // First onto its screen, whose scale the rest needs.
            _window.AppWindow.Move(new PointInt32((int)stored.Bounds.X, (int)stored.Bounds.Y));
        }

        var scale = Native.GetDpiForWindow(Handle) / 96.0;
        var wanted = stored?.Bounds ?? new ScreenRect(double.MinValue, 0, width * scale, height * scale);
        var bounds = WindowPlacement.Fit(wanted, WorkAreas());
        _window.AppWindow.MoveAndResize(new RectInt32((int)bounds.X, (int)bounds.Y, (int)bounds.Width, (int)bounds.Height));
        Remember();
        SetMinimumSize();
        if (stored?.IsMaximized == true)
        {
            Presenter.Maximize();
        }
    }

    public void BringToFront()
    {
        if (Presenter.State == OverlappedPresenterState.Minimized)
        {
            Presenter.Restore();
        }

        _window.AppWindow.Show();
        _window.Activate();
        _ = Native.SetForegroundWindow(Handle);
    }

    /// <summary>The main screen first.</summary>
    private static List<ScreenRect> WorkAreas()
    {
        var areas = new List<ScreenRect>();
        var displays = DisplayArea.FindAll();
        for (var index = 0; index < displays.Count; index++) // By index: enumerating this list throws.
        {
            var area = displays[index].WorkArea;
            areas.Insert(displays[index].IsPrimary ? 0 : areas.Count, new ScreenRect(area.X, area.Y, area.Width, area.Height));
        }

        return areas;
    }

    private void Remember()
    {
        var (place, size) = (_window.AppWindow.Position, _window.AppWindow.Size);
        _bounds = new ScreenRect(place.X, place.Y, size.Width, size.Height);
    }

    private void SetMinimumSize()
    {
        var scale = Native.GetDpiForWindow(Handle) / 96.0;
        Presenter.PreferredMinimumWidth = (int)(_minimumWidth * scale);
        Presenter.PreferredMinimumHeight = (int)(_minimumHeight * scale);
    }

    private void ApplyTheme()
    {
        var theme = App.Model.Preferences.Theme;
        _root.RequestedTheme = ThemeOf(theme);
        _window.AppWindow.TitleBar.PreferredTheme = _isAlwaysDark || theme == AppTheme.Dark ? TitleBarTheme.Dark
            : theme == AppTheme.Light ? TitleBarTheme.Light
            : TitleBarTheme.UseDefaultAppMode;
    }

    public static ElementTheme ThemeOf(AppTheme theme) => theme switch
    {
        AppTheme.Light => ElementTheme.Light,
        AppTheme.Dark => ElementTheme.Dark,
        _ => ElementTheme.Default,
    };
}

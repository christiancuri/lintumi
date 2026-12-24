using System.ComponentModel;
using Lintumi.App.Controls;
using Lintumi.App.Main;
using Lintumi.Desktop;
using Lintumi.Desktop.Settings;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;

namespace Lintumi.App;

/// <summary>The messages, or the code to link this PC. Closing it only hides it: the app stays by the clock.</summary>
public sealed partial class MainWindow : Window
{
    private const VirtualKey Comma = (VirtualKey)188;

    private readonly AppModel _model = App.Model;
    private readonly SettingsFile _settings;
    private readonly WindowFrame _frame;
    private bool _isPlaced;

    internal MainWindow(SettingsFile settings)
    {
        _settings = settings;
        InitializeComponent();
        _frame = new WindowFrame(this, Root, Strip, StripTitle, 960, 600);
        StripTitle.Text = "lintumi";
        AppWindow.Closing += (_, e) =>
        {
            e.Cancel = true;
            Conceal();
        };
        Activated += (_, e) => _model.IsWindowActive = e.WindowActivationState != WindowActivationState.Deactivated;
        _model.PropertyChanged += OnModelChanged;
        Root.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
        Shortcut(VirtualKey.N, VirtualKeyModifiers.Control, WhenLinked(() => _model.WriteNew()));
        Shortcut(VirtualKey.K, VirtualKeyModifiers.Control, WhenLinked(_model.Search));
        Shortcut(VirtualKey.F, VirtualKeyModifiers.Control, WhenLinked(_model.Search));
        Root.PreviewKeyDown += OnPreviewKeyDown;
        Shortcut(VirtualKey.W, VirtualKeyModifiers.Control, Always(Conceal));
        Shortcut(VirtualKey.Escape, VirtualKeyModifiers.None, () => (Host.Content as MainPage)?.GoBack() == true);
        ShowPhase();
    }

    /// <summary>In front, on the screen where it was the last time.</summary>
    internal void Present()
    {
        if (!_isPlaced)
        {
            _isPlaced = true;
            _frame.Place(WindowPlacement.Load(_settings), 1280, 800);
        }

        _frame.BringToFront();
        _model.IsMainOpen = true;
    }

    internal void SavePlacement()
    {
        if (_isPlaced)
        {
            _frame.Placement.Save(_settings);
        }
    }

    private void Conceal()
    {
        SavePlacement();
        AppWindow.Hide();
        _model.IsWindowActive = false;
        _model.IsMainOpen = false;
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppModel.Phase))
        {
            ShowPhase();
        }
    }

    private void ShowPhase()
    {
        var isLinking = _model.Phase == AppPhase.Unlinked;
        Host.Content = _model.Phase switch
        {
            AppPhase.Linked => new MainPage(),
            AppPhase.Unlinked => new LinkPage(),
            _ => null,
        };
        // The page to link is teal to the top, with its own name.
        Strip.Opacity = isLinking ? 0 : 1;
        Root.Style = Look.Style(isLinking ? "BrandRoot" : "NavRoot");
        _frame.IsAlwaysDark = isLinking;
    }

    /// <summary>Ctrl+comma. A text field keeps that key from the accelerators.</summary>
    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Comma && IsDown(VirtualKey.Control) && !IsDown(VirtualKey.Menu) && !IsDown(VirtualKey.Shift))
        {
            e.Handled = true;
            _model.ShowSettings();
        }
    }

    private static bool IsDown(VirtualKey key) => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private Func<bool> WhenLinked(Action action) => () =>
    {
        if (_model.Phase != AppPhase.Linked)
        {
            return false;
        }

        action();
        return true;
    };

    private static Func<bool> Always(Action action) => () =>
    {
        action();
        return true;
    };

    private void Shortcut(VirtualKey key, VirtualKeyModifiers modifiers, Func<bool> action)
    {
        var accelerator = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
        accelerator.Invoked += (_, e) => e.Handled = action();
        Root.KeyboardAccelerators.Add(accelerator);
    }
}

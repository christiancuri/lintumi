using System.ComponentModel;
using Lintumi.App.Controls;
using Lintumi.App.Platform;
using Lintumi.Core;
using Lintumi.Desktop;
using Lintumi.Desktop.Rows;
using Lintumi.Desktop.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Lintumi.App.Tray;

/// <summary>What a click on the bird opens: the last codes and conversations.</summary>
public sealed partial class PanelWindow : Window
{
    private const double PanelWidth = 380;
    private const double PanelHeight = 560;
    private const double Gap = 12;

    /// <summary>The click that closes the panel is on the bird, which would open it again.</summary>
    private static readonly TimeSpan SameClick = TimeSpan.FromMilliseconds(300);

    private readonly AppModel _model = App.Model;
    private readonly UpdatesModel _updates = App.Updates;
    private readonly RowBuilder _builder = new(App.Model);
    private readonly FloatingFrame _frame;
    private DateTimeOffset _hiddenAt;

    public PanelWindow()
    {
        InitializeComponent();
        _frame = new FloatingFrame(this, Root, _model.Preferences, takesFocus: true);
        Activated += (_, e) =>
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated)
            {
                Conceal();
            }
        };
        var escape = new KeyboardAccelerator { Key = VirtualKey.Escape };
        escape.Invoked += (_, e) =>
        {
            e.Handled = true;
            Conceal();
        };
        Root.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
        Root.KeyboardAccelerators.Add(escape);
        _model.PropertyChanged += OnChanged;
        _updates.PropertyChanged += OnChanged;
    }

    /// <param name="icon">The bird, in pixels. Null puts the panel in the corner of the main screen.</param>
    internal void Toggle(ScreenRect? icon)
    {
        if (AppWindow.IsVisible)
        {
            Conceal();
        }
        else if (DateTimeOffset.UtcNow - _hiddenAt > SameClick)
        {
            Present(icon);
        }
    }

    internal void Present(ScreenRect? icon)
    {
        Show();
        var point = icon is { } at ? new Native.Point { X = (int)(at.X + (at.Width / 2)), Y = (int)(at.Y + (at.Height / 2)) } : default;
        var (area, scale) = Native.Screen(Native.MonitorFromPoint(point, 1));
        double gap = Gap * scale, width = PanelWidth * scale, height = Math.Min(PanelHeight * scale, area.Height - (2 * gap));
        double left = area.X + gap, right = area.X + area.Width - width - gap;
        double top = area.Y + gap, bottom = area.Y + area.Height - height - gap;
        var x = icon is null ? right : Math.Clamp(point.X - (width / 2), left, right);
        var y = icon is not null && point.Y < area.Y + (area.Height / 2) ? top : bottom;
        _frame.Place(x, y, width, height);
        AppWindow.Show();
        Activate();
        _ = Native.SetForegroundWindow(_frame.Handle);
        OpenButton.Focus(FocusState.Programmatic);
    }

    private void Conceal()
    {
        if (AppWindow.IsVisible)
        {
            _hiddenAt = DateTimeOffset.UtcNow;
            AppWindow.Hide();
        }
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (AppWindow.IsVisible)
        {
            Show();
        }
    }

    private void Show()
    {
        var t = _model.T;
        var isLinked = _model.Phase == AppPhase.Linked;
        PhoneState.Text = isLinked ? _model.PhoneTitle : "";
        Look.Name(MenuButton, t["Settings"]);
        Linked.Visibility = Look.ShownIf(isLinked);
        Unlinked.Visibility = Look.ShownIf(!isLinked);
        UnlinkedText.Text = t["Link this PC to your phone"];
        OpenButton.Content = t["Open lintumi"];
        NewText.Text = t["New text"];
        AutomationProperties.SetName(NewButton, t["New text"]);
        NewButton.Visibility = Look.ShownIf(isLinked);
        NewColumn.Width = isLinked ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        UpdateButton.Visibility = Look.ShownIf(_updates.ReadyVersion is not null);
        UpdateButton.Content = t.Format("Update to {0}", _updates.ReadyVersion ?? "");

        var codes = _builder.PanelCodes(DateTimeOffset.UtcNow);
        var conversations = _builder.PanelConversations(codes.Count > 0);
        CodesTitle.Text = t["Recent codes"];
        CodesTitle.Visibility = Codes.Visibility = Look.ShownIf(codes.Count > 0);
        MessagesTitle.Text = t["Messages"];
        MessagesTitle.Margin = new Thickness(0, codes.Count > 0 ? 8 : 0, 0, 0);
        Empty.Text = t["Nothing here"];
        Empty.Visibility = Look.ShownIf(conversations.Count == 0);
        Fill(Codes, codes, () => new CodeRowView());
        Fill(Conversations, conversations, () => new PanelRowView(this));
    }

    /// <summary>Changes the lines in place, so that the keyboard stays where it is.</summary>
    private static void Fill(StackPanel panel, IReadOnlyList<RowContent> contents, Func<RowView> make)
    {
        while (panel.Children.Count > contents.Count)
        {
            panel.Children.RemoveAt(panel.Children.Count - 1);
        }

        for (var index = 0; index < contents.Count; index++)
        {
            if (index == panel.Children.Count)
            {
                panel.Children.Add(make());
            }

            ((RowView)panel.Children[index]).Row = new Row(contents[index]);
        }
    }

    internal void Open(string id)
    {
        Conceal();
        if (_model.Inbox.Conversation(id) is { } conversation)
        {
            _model.Open(conversation);
        }
    }

    private void OnOpen(object sender, RoutedEventArgs e)
    {
        Conceal();
        _model.ShowMain();
    }

    private void OnNew(object sender, RoutedEventArgs e)
    {
        Conceal();
        _model.WriteNew();
    }

    private void OnUpdate(object sender, RoutedEventArgs e)
    {
        Conceal();
        App.CheckForUpdates();
    }

    private void OnMenu(object sender, RoutedEventArgs e)
    {
        var t = _model.T;
        var menu = new MenuFlyout();
        Add(t["Settings…"], () => _model.ShowSettings());
        if (_updates.IsAvailable)
        {
            Add(t["Check for updates…"], App.CheckForUpdates);
        }

        menu.Items.Add(new MenuFlyoutSeparator());
        Add(t["Quit lintumi"], App.Quit);
        menu.ShowAt(MenuButton);

        void Add(string text, Action action)
        {
            var item = new MenuFlyoutItem { Text = text };
            item.Click += (_, _) =>
            {
                Conceal();
                action();
            };
            menu.Items.Add(item);
        }
    }
}

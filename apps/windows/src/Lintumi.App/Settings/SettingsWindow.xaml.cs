using Lintumi.App.Controls;
using Lintumi.Desktop.Settings;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Lintumi.App.Settings;

public sealed partial class SettingsWindow : Window
{
    private readonly WindowFrame _frame;
    private SettingsPane _pane;

    internal SettingsWindow()
    {
        InitializeComponent();
        _frame = new WindowFrame(this, Root, Strip, StripTitle, 0, 0);
        var presenter = (OverlappedPresenter)AppWindow.Presenter;
        (presenter.IsResizable, presenter.IsMaximizable) = (false, false);
        _frame.Place(null, 932, 720);
        (GeneralItem.Tag, CodesItem.Tag, NotificationsItem.Tag) = (SettingsPane.General, SettingsPane.Codes, SettingsPane.Notifications);
        (PhoneItem.Tag, AboutItem.Tag) = (SettingsPane.Phone, SettingsPane.About);
        Root.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;
        var close = new KeyboardAccelerator { Key = VirtualKey.W, Modifiers = VirtualKeyModifiers.Control };
        close.Invoked += (_, e) =>
        {
            e.Handled = true;
            Close();
        };
        Root.KeyboardAccelerators.Add(close);
        // The user may come back from the settings of Windows.
        Activated += (_, _) => (Host.Content as NotificationsPane)?.Show();
        Follow.While(Root, App.Model, change =>
        {
            if (change is null)
            {
                ShowTexts();
            }
        });
    }

    /// <param name="pane">Null keeps the one on the screen.</param>
    internal void Present(SettingsPane? pane)
    {
        if (pane is { } chosen)
        {
            Show(chosen);
        }
        else if (Host.Content is null)
        {
            Show(SettingsPane.General);
        }

        _frame.BringToFront();
    }

    private void Show(SettingsPane pane)
    {
        if (_pane != pane || Host.Content is null)
        {
            _pane = pane;
            Host.Content = pane switch
            {
                SettingsPane.General => new GeneralPane(),
                SettingsPane.Codes => new CodesPane(),
                SettingsPane.Notifications => new NotificationsPane(),
                SettingsPane.Phone => new PhonePane(),
                _ => new AboutPane(),
            };
        }

        foreach (var item in new[] { GeneralItem, CodesItem, NotificationsItem, PhoneItem, AboutItem })
        {
            item.IsChecked = (SettingsPane)item.Tag == pane;
        }

        ShowTexts();
    }

    private void ShowTexts()
    {
        var t = App.Model.T;
        Title = StripTitle.Text = t["Settings"];
        AutomationProperties.SetName(Panes, t["Settings"]);
        Name(GeneralItem, GeneralText, t["General"]);
        Name(CodesItem, CodesText, t["Codes"]);
        Name(NotificationsItem, NotificationsText, t["Notifications"]);
        Name(PhoneItem, PhoneText, t["Phone"]);
        Name(AboutItem, AboutText, t["About"]);
        PaneTitle.Text = (_pane switch
        {
            SettingsPane.General => GeneralText,
            SettingsPane.Codes => CodesText,
            SettingsPane.Notifications => NotificationsText,
            SettingsPane.Phone => PhoneText,
            _ => AboutText,
        }).Text;
    }

    private static void Name(RadioButton item, TextBlock label, string text)
    {
        label.Text = text;
        AutomationProperties.SetName(item, text);
    }

    private void OnChosen(object sender, RoutedEventArgs e) => Show((SettingsPane)((FrameworkElement)sender).Tag);
}

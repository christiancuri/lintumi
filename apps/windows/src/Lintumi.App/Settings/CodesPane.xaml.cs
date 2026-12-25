using Lintumi.App.Controls;
using Lintumi.Core;
using Lintumi.Desktop.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Lintumi.App.Settings;

public sealed partial class CodesPane : UserControl
{
    private readonly Preferences _preferences = App.Model.Preferences;
    private bool _isShowing;

    public CodesPane()
    {
        InitializeComponent();
        (TopCenter.Tag, TopRight.Tag, BottomCenter.Tag, BottomRight.Tag) =
            (PopupPosition.TopCenter, PopupPosition.TopRight, PopupPosition.BottomCenter, PopupPosition.BottomRight);
        foreach (var seconds in PopupClock.Choices)
        {
            var item = new RadioButton
            {
                Tag = seconds,
                Content = $"{seconds} s",
                GroupName = "Seconds",
                Height = 30,
                CornerRadius = new CornerRadius(15),
                Style = (Style)Application.Current.Resources["ChoiceItem"],
            };
            item.Checked += OnSeconds;
            Seconds.Children.Add(item);
        }

        Follow.While(this, App.Model, change =>
        {
            if (change is null)
            {
                Show();
            }
        });
    }

    private void Show()
    {
        _isShowing = true;
        var t = App.Model.T;
        PositionRow.Show(t["Where the pop-up shows"], t["On the screen you are using, above the taskbar"]);
        AutomationProperties.SetName(Positions, t["Where the pop-up shows"]);
        TryButton.Content = t["Try it"];
        TopCenter.Content = t["Top center"];
        TopRight.Content = t["Top right"];
        BottomCenter.Content = t["Bottom center"];
        BottomRight.Content = t["Bottom right"];
        foreach (var item in new[] { TopCenter, TopRight, BottomCenter, BottomRight })
        {
            item.IsChecked = (PopupPosition)item.Tag == _preferences.Position;
        }

        SecondsRow.Show(t["Close by itself after"], t["The pointer over the card keeps it open"]);
        AutomationProperties.SetName(Seconds, t["Close by itself after"]);
        foreach (var item in Seconds.Children.Cast<RadioButton>())
        {
            item.IsChecked = (int)item.Tag == _preferences.PopupSeconds;
        }

        ShowsRow.Show(t["Show codes over other apps"], t["A small card with a copy button, without taking the focus"]);
        SoundRow.Show(t["Play a sound when a code arrives"]);
        CopiesRow.Show(t["Copy codes automatically"], t["Skips the button. The card says what was copied"]);
        ClearsRow.Show(t["Clear the clipboard after 90 seconds"], t["Only if you have not copied something else"]);
        ReadsRow.Show(t["Mark as read on the phone after copying"], t["The notification leaves the phone too"]);
        HidesRow.Show(t["Hide codes while sharing the screen"], t["The card stays out of calls and recordings"]);
        ShowsSwitch.IsOn = _preferences.ShowsCodes;
        SoundSwitch.IsOn = _preferences.PlaysSound;
        CopiesSwitch.IsOn = _preferences.CopiesCodes;
        ClearsSwitch.IsOn = _preferences.ClearsClipboard;
        ReadsSwitch.IsOn = _preferences.MarksRead;
        HidesSwitch.IsOn = _preferences.HidesFromSharing;
        _isShowing = false;
    }

    private void OnTry(object sender, RoutedEventArgs e) => App.Model.TryPopup();

    private void OnPosition(object sender, RoutedEventArgs e)
    {
        if (!_isShowing)
        {
            _preferences.Position = (PopupPosition)((FrameworkElement)sender).Tag;
        }
    }

    private void OnSeconds(object sender, RoutedEventArgs e)
    {
        if (!_isShowing)
        {
            _preferences.PopupSeconds = (int)((FrameworkElement)sender).Tag;
        }
    }

    private void OnSwitch(object sender, RoutedEventArgs e)
    {
        if (!_isShowing)
        {
            _preferences.ShowsCodes = ShowsSwitch.IsOn;
            _preferences.PlaysSound = SoundSwitch.IsOn;
            _preferences.CopiesCodes = CopiesSwitch.IsOn;
            _preferences.ClearsClipboard = ClearsSwitch.IsOn;
            _preferences.MarksRead = ReadsSwitch.IsOn;
            _preferences.HidesFromSharing = HidesSwitch.IsOn;
        }
    }
}

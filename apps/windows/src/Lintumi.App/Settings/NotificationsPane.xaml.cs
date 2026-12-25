using Lintumi.App.Controls;
using Lintumi.Desktop.Notifications;
using Lintumi.Desktop.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Lintumi.App.Settings;

public sealed partial class NotificationsPane : UserControl
{
    private readonly Preferences _preferences = App.Model.Preferences;
    private bool _isShowing;

    public NotificationsPane()
    {
        InitializeComponent();
        Follow.While(this, App.Model, change =>
        {
            if (change is null)
            {
                Show();
            }
        });
    }

    internal void Show()
    {
        _isShowing = true;
        var t = App.Model.T;
        RefusedRow.Show(t["Windows is not letting lintumi notify you"]);
        RefusedButton.Content = t["Open Windows settings"];
        Refused.Visibility = Look.ShownIf(App.Model.Notifications.Access == NotificationAccess.Refused);
        NotifiesRow.Show(t["Notify about new texts"], t["Codes and links have their own card"]);
        ShowsTextRow.Show(t["Show the text in the notification"], t["When off, it only says “New text”"]);
        SoundRow.Show(t["Play a sound"]);
        NotifiesSwitch.IsOn = _preferences.NotifiesTexts;
        ShowsTextSwitch.IsOn = _preferences.ShowsTextInNotifications;
        SoundSwitch.IsOn = _preferences.PlaysNotificationSound;
        ShowsTextSwitch.IsEnabled = SoundSwitch.IsEnabled = _preferences.NotifiesTexts;
        _isShowing = false;
    }

    private void OnOpenSettings(object sender, RoutedEventArgs e) => App.Model.Notifications.OpenSystemSettings();

    private void OnSwitch(object sender, RoutedEventArgs e)
    {
        if (!_isShowing)
        {
            _preferences.NotifiesTexts = NotifiesSwitch.IsOn;
            _preferences.ShowsTextInNotifications = ShowsTextSwitch.IsOn;
            _preferences.PlaysNotificationSound = SoundSwitch.IsOn;
            Show();
        }
    }
}

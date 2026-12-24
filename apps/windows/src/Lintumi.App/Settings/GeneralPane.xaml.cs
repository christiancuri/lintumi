using System.ComponentModel;
using Lintumi.App.Controls;
using Lintumi.Desktop;
using Lintumi.Desktop.Localization;
using Lintumi.Desktop.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace Lintumi.App.Settings;

public sealed partial class GeneralPane : UserControl
{
    private readonly Preferences _preferences = App.Model.Preferences;
    private readonly UpdatesModel _updates = App.Updates;
    private readonly IStartup _startup = App.Startup;
    private bool _isShowing;

    public GeneralPane()
    {
        InitializeComponent();
        (SystemLanguage.Tag, English.Tag, Portuguese.Tag) = (AppLanguage.System, AppLanguage.English, AppLanguage.Portuguese);
        (SystemTheme.Tag, LightTheme.Tag, DarkTheme.Tag) = (AppTheme.System, AppTheme.Light, AppTheme.Dark);
        AutomationProperties.SetLiveSetting(UpdatesRow, AutomationLiveSetting.Polite);
        Follow.While(this, App.Model, change =>
        {
            if (change is null)
            {
                Show();
            }
        });
        Loaded += (_, _) => _updates.PropertyChanged += OnUpdatesChanged;
        Unloaded += (_, _) => _updates.PropertyChanged -= OnUpdatesChanged;
    }

    private void Show()
    {
        _isShowing = true;
        var t = App.Model.T;
        var isBlocked = _startup.IsBlocked;
        StartupRow.Show(
            t["Start with Windows"],
            t[isBlocked ? "Turned off by Windows. Allow lintumi in Settings, under Startup apps" : "Codes show up without opening anything"]);
        StartupSwitch.IsOn = _startup.IsOn && !isBlocked;
        LanguageRow.Show(t["Language"]);
        (SystemLanguage.Content, English.Content, Portuguese.Content) = (t["System"], "English", "Português");
        foreach (var item in new[] { SystemLanguage, English, Portuguese })
        {
            item.IsChecked = (AppLanguage)item.Tag == _preferences.Language;
        }

        ThemeRow.Show(t["Theme"]);
        (SystemTheme.Content, LightTheme.Content, DarkTheme.Content) = (t["System"], t["Light"], t["Dark"]);
        foreach (var item in new[] { SystemTheme, LightTheme, DarkTheme })
        {
            item.IsChecked = (AppTheme)item.Tag == _preferences.Theme;
        }

        AutomaticRow.Show(t["Update automatically"], t["Checks every hour"]);
        AutomaticSwitch.IsOn = _updates.AutomaticChecks;
        AutomaticRow.Visibility = UpdatesRow.Visibility = Look.ShownIf(_updates.IsAvailable);
        ShowUpdates();
        _isShowing = false;
    }

    private void ShowUpdates()
    {
        var t = App.Model.T;
        UpdatesRow.Show(t["Updates"], _updates.StatusText);
        UpdatesButton.Content = t[_updates.ReadyVersion is null ? "Check now" : "Restart to update"];
        UpdatesButton.IsEnabled = !_updates.IsWorking;
    }

    private void OnUpdatesChanged(object? sender, PropertyChangedEventArgs e)
    {
        ShowUpdates();
        Look.Announce(UpdatesRow);
    }

    private void OnStartup(object sender, RoutedEventArgs e)
    {
        if (_isShowing)
        {
            return;
        }

        try
        {
            if (StartupSwitch.IsOn && _startup.IsBlocked)
            {
                _startup.OpenWindowsSettings(); // Only the user may turn that one on.
            }
            else
            {
                _startup.Turn(StartupSwitch.IsOn);
            }
        }
        catch (Exception error) when (error is UnauthorizedAccessException or System.Security.SecurityException or IOException or Win32Exception)
        {
            Program.Log.Error("startup", error);
        }

        Show();
    }

    private void OnLanguage(object sender, RoutedEventArgs e)
    {
        if (!_isShowing)
        {
            _preferences.Language = (AppLanguage)((FrameworkElement)sender).Tag;
        }
    }

    private void OnTheme(object sender, RoutedEventArgs e)
    {
        if (!_isShowing)
        {
            _preferences.Theme = (AppTheme)((FrameworkElement)sender).Tag;
        }
    }

    private void OnAutomatic(object sender, RoutedEventArgs e)
    {
        if (!_isShowing)
        {
            _updates.AutomaticChecks = AutomaticSwitch.IsOn;
        }
    }

    private void OnUpdates(object sender, RoutedEventArgs e) => App.CheckForUpdates();
}

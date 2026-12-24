using Lintumi.App.Controls;
using Lintumi.Desktop;
using Lintumi.Desktop.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Lintumi.App.Main;

public sealed partial class LinkPage : UserControl
{
    private readonly AppModel _model = App.Model;

    public LinkPage()
    {
        InitializeComponent();
        Follow.While(this, _model, Show);
    }

    private string Server => ServerBox.Text.Trim();

    private bool IsServerFine => Server.Length == 0 || Preferences.ServerUrl(Server) is not null;

    private void Show(string? change)
    {
        var t = _model.T;
        Heading.Text = t["Link this PC to your phone"];
        Unlinked.Text = t["Your phone unlinked this PC. Its texts are no longer here."];
        Unlinked.Visibility = Look.ShownIf(_model.WasUnlinked);
        Step1.Text = t["Open lintumi on your Android phone."];
        Step2.Text = t["Tap the laptop icon, then Link a device."];
        Step3.Text = t["Point the camera at this code."];
        Promise.Text = t["Your phone hands this PC the key to your texts. Our server only stores them locked."];
        Notice.Text = _model.Notice ?? "";
        Notice.Visibility = Look.ShownIf(_model.Notice is not null);
        OfflineText.Text = t["No connection to the server. Trying again."];
        ServerButton.Content = t.Format("Server: {0}", _model.Preferences.Server.Host);
        ServerButton.Visibility = Look.ShownIf(!_model.IsLocked);
        ServerTitle.Text = t["Server address"];
        AutomationProperties.SetName(ServerBox, t["Server address"]);
        ServerHelp.Text = t["Only for your own server. It must start with https://"];
        SaveButton.Content = t["Save"];

        // An account that did not open is still here: no code, or a new link would take its place.
        Card.Visibility = Look.ShownIf(!_model.IsLocked);
        Preparing.IsActive = _model.LinkState is LinkState.Preparing;
        Offline.Visibility = Look.ShownIf(_model.LinkState is LinkState.Offline);
        Code.Visibility = Look.ShownIf(_model.LinkState is LinkState.Code);
        AutomationProperties.SetName(Qr, t["QR code to link this PC"]);
        Qr.Text = (_model.LinkState as LinkState.Code)?.Text;
        if (change == nameof(AppModel.Notice) && _model.Notice is not null)
        {
            Look.Announce(Notice);
        }

        if (change == nameof(AppModel.LinkState) && _model.LinkState is LinkState.Offline)
        {
            Look.Announce(OfflineText);
        }
    }

    private void OnServerOpening(object? sender, object e) => ServerBox.Text = _model.Preferences.CustomServer ?? Preferences.DefaultServer;

    private void OnServerChanged(object sender, TextChangedEventArgs e) => SaveButton.IsEnabled = IsServerFine;

    private void OnServerKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            SaveServer();
        }
    }

    private void OnServerSaved(object sender, RoutedEventArgs e) => SaveServer();

    private void SaveServer()
    {
        if (IsServerFine)
        {
            _model.UseServer(Server.Length == 0 || Server == Preferences.DefaultServer ? null : Server);
            ServerButton.Flyout.Hide();
            Show(null);
        }
    }
}

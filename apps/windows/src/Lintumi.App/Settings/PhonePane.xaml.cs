using Lintumi.App.Controls;
using Lintumi.Desktop;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Lintumi.App.Settings;

public sealed partial class PhonePane : UserControl
{
    private readonly AppModel _model = App.Model;

    public PhonePane()
    {
        InitializeComponent();
        Follow.While(this, _model, _ => Show());
    }

    private void Show()
    {
        var t = _model.T;
        var isLinked = _model.Phase == AppPhase.Linked;
        Linked.Visibility = Promise.Visibility = Look.ShownIf(isLinked);
        LinkRow.Visibility = Look.ShownIf(!isLinked);
        PhoneRow.Show(_model.PhoneTitle, _model.PhoneDetail);
        AccountRow.Show(t["Account"], _model.Email);
        ServerRow.Show(t["Server"], _model.Preferences.Server.Host);
        UnlinkRow.Show(t["Unlink this PC"], t["The texts leave this PC and stay on your phone"]);
        UnlinkButton.Content = t["Unlink…"];
        PromiseText.Text = t["Texts, numbers and names are encrypted between your phone and this PC. Our server cannot read them."];
        LinkRow.Show(t["Not linked yet"], t["Scan a code with your phone to see your texts here"]);
        LinkButton.Content = t["Link this PC"];
    }

    private void OnUnlink(object sender, RoutedEventArgs e) => _model.Confirmation = new Confirmation.Unlink();

    private void OnLink(object sender, RoutedEventArgs e) => _model.ShowMain();
}

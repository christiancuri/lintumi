using Lintumi.App.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Lintumi.App.Settings;

public sealed partial class AboutPane : UserControl
{
    private static readonly Uri Source = new("https://github.com/christiancuri/lintumi");

    public AboutPane()
    {
        InitializeComponent();
        Look.Name(SourceButton, Source.Host + Source.AbsolutePath);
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
        var t = App.Model.T;
        VersionText.Text = t.Format("Version {0}", App.Updates.Version);
        SourceRow.Show(t["Source code"], t["Free software, under the AGPL-3.0 license"]);
    }

    private void OnSource(object sender, RoutedEventArgs e) => App.Shell.OpenLink(Source);
}

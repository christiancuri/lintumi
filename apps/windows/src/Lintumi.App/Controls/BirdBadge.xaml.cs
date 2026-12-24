using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Lintumi.App.Controls;

/// <summary>The mark on its teal square.</summary>
public sealed partial class BirdBadge : UserControl
{
    public BirdBadge() => InitializeComponent();

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        Tile.CornerRadius = new CornerRadius(e.NewSize.Width * 0.28);
        Mark.Width = e.NewSize.Width * 0.7;
    }
}

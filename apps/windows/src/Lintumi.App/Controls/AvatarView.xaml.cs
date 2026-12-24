using Lintumi.Desktop.Rows;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Lintumi.App.Controls;

public sealed partial class AvatarView : UserControl
{
    public AvatarView() => InitializeComponent();

    internal void Show(Avatar avatar)
    {
        Circle.Style = (Style)Resources[avatar.Tone + "Circle"];
        Letters.Style = (Style)Resources[avatar.Tone + "Letters"];
        Letters.FontSize = Width > 40 ? 14 : 12;
        Letters.Text = avatar.Text;
    }
}

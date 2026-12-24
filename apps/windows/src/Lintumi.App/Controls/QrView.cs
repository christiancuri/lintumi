using System.Runtime.InteropServices.WindowsRuntime;
using Lintumi.Desktop;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Lintumi.App.Controls;

/// <summary>A QR code whose squares are whole pixels of the screen, so that a camera sees clean edges.</summary>
public sealed partial class QrView : UserControl
{
    private const double Room = 340;

    private readonly Image _image = new() { Stretch = Microsoft.UI.Xaml.Media.Stretch.Fill };
    private string? _text;
    private double _scale;

    public QrView()
    {
        Content = _image;
        IsTabStop = false;
        Loaded += (_, _) =>
        {
            Draw();
            XamlRoot.Changed += (_, _) => Draw();
        };
    }

    public string? Text
    {
        get => _text;
        set
        {
            if (_text != value)
            {
                (_text, _scale) = (value, 0);
                Draw();
            }
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private void Draw()
    {
        if (_text is null || XamlRoot is not { } root || _scale == root.RasterizationScale)
        {
            return;
        }

        _scale = root.RasterizationScale;
        var code = QrCode.Encode(_text);
        var square = Math.Max(1, (int)(Room * _scale / code.Size));
        var side = code.Size * square;
        var pixels = new byte[side * side * 4];
        for (var y = 0; y < side; y++)
        {
            for (var x = 0; x < side; x++)
            {
                var isDark = code.IsDark(x / square, y / square);
                var at = ((y * side) + x) * 4;
                // DarkInk, blue first.
                (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]) = isDark ? ((byte)0x14, (byte)0x16, (byte)0x0B, (byte)0xFF) : ((byte)0xFF, (byte)0xFF, (byte)0xFF, (byte)0xFF);
            }
        }

        var bitmap = new WriteableBitmap(side, side);
        using (var stream = bitmap.PixelBuffer.AsStream())
        {
            stream.Write(pixels);
        }

        _image.Source = bitmap;
        _image.Width = _image.Height = side / _scale;
    }

    private sealed partial class Peer(QrView owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override string GetClassNameCore() => nameof(QrView);
    }
}

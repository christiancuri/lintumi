using System.Runtime.InteropServices;
using Lintumi.App.Controls;
using Lintumi.Core;
using Lintumi.Desktop.Rows;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;

namespace Lintumi.App.Main;

/// <summary>A picture, or a card for any other file.</summary>
public sealed partial class AttachmentView : UserControl
{
    /// <summary>Enough for the largest size on the screen at 300%, whatever the picture says it is.</summary>
    private const int DecodeWidth = 840;

    private readonly Attachment _attachment;

    public AttachmentView(Attachment attachment)
    {
        _attachment = attachment;
        InitializeComponent();
        var t = App.Model.T;
        KindIcon.Text = attachment.IsImage ? Glyphs.Photo : Glyphs.File;
        FileTitle.Text = attachment.Name.Length > 0 ? attachment.Name : t["File"];
        Detail.Text = FileSize.Text(attachment.Size, t.Culture);
        SaveButton.Content = t["Save…"];
        AutomationProperties.SetName(Picture, t["Photo"]);
        if (attachment.IsImage)
        {
            _ = LoadAsync();
        }
    }

    private async Task LoadAsync()
    {
        if (await App.Pictures.LoadAsync(_attachment, DecodeWidth) is { } picture)
        {
            Picture.Source = picture;
            PictureFrame.Visibility = Visibility.Visible;
            FileCard.Visibility = Visibility.Collapsed;
        }
        else
        {
            Detail.Text = App.Model.T["Could not be opened"];
        }
    }

    private void OnSave(object sender, RoutedEventArgs e) => _ = App.Model.SaveAsync(_attachment);
}

/// <summary>The pictures seen lately, so that scrolling back does not fetch them again.</summary>
internal sealed class PictureCache
{
    private const int Capacity = 60;

    private readonly Dictionary<string, BitmapImage> _pictures = new(StringComparer.Ordinal);
    private readonly Queue<string> _order = new();

    public async Task<BitmapImage?> LoadAsync(Attachment attachment, int width)
    {
        if (_pictures.TryGetValue(attachment.Id, out var known))
        {
            return known;
        }

        if (await App.Model.LoadAsync(attachment) is not { } data)
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(data).AsRandomAccessStream();
            var decoder = await BitmapDecoder.CreateAsync(stream);
            var picture = new BitmapImage();
            if (decoder.PixelWidth > width)
            {
                picture.DecodePixelWidth = width;
            }

            stream.Seek(0);
            await picture.SetSourceAsync(stream);

            if (_pictures.TryAdd(attachment.Id, picture))
            {
                _order.Enqueue(attachment.Id);
            }

            if (_order.Count > Capacity)
            {
                _pictures.Remove(_order.Dequeue());
            }

            return picture;
        }
        catch (COMException)
        {
            return null; // Not a picture after all.
        }
    }

    public void Clear()
    {
        _pictures.Clear();
        _order.Clear();
    }
}

using System.ComponentModel;
using Lintumi.App.Platform;
using Lintumi.Desktop;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Lintumi.App;

/// <summary>Asks before deleting or unlinking, over the window in use.</summary>
internal sealed class ConfirmationDialog
{
    private readonly AppModel _model;
    private readonly DesktopShell _shell;
    private bool _isOpen;

    public ConfirmationDialog(AppModel model, DesktopShell shell)
    {
        (_model, _shell) = (model, shell);
        model.PropertyChanged += OnChanged;
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppModel.Confirmation) && _model.Confirmation is { } confirmation && !_isOpen)
        {
            _ = AskAsync(confirmation);
        }
    }

    private async Task AskAsync(Confirmation confirmation)
    {
        if (_shell.Front?.Content is not FrameworkElement { XamlRoot: { } root } owner)
        {
            _model.Confirmation = null;
            return;
        }

        var t = _model.T;
        var (title, text) = confirmation switch
        {
            Confirmation.DeleteConversation => (t["Delete this conversation?"], t["All its texts are deleted from the phone and from every linked device. This cannot be undone."]),
            Confirmation.DeleteMessage => (t["Delete this text?"], t["It is deleted from the phone and from every linked device. This cannot be undone."]),
            _ => (t["Unlink this PC?"], t["The texts leave this PC and stay on your phone. To use lintumi here again, link it again."]),
        };
        var dialog = new ContentDialog
        {
            XamlRoot = root,
            RequestedTheme = owner.ActualTheme,
            Style = (Style)Application.Current.Resources["DefaultContentDialogStyle"],
            Title = title,
            Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = t[confirmation is Confirmation.Unlink ? "Unlink" : "Delete"],
            CloseButtonText = t["Cancel"],
            DefaultButton = ContentDialogButton.Close,
        };
        _isOpen = true;
        ContentDialogResult answer;
        try
        {
            answer = await dialog.ShowAsync();
        }
        finally
        {
            _isOpen = false;
            _model.Confirmation = null;
        }

        if (answer == ContentDialogResult.Primary)
        {
            await _model.ConfirmAsync(confirmation);
        }
    }
}

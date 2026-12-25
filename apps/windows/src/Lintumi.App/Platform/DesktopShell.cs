using Lintumi.App.Settings;
using Lintumi.Desktop;
using Lintumi.Desktop.Settings;
using Microsoft.UI.Xaml;
using Microsoft.Windows.Storage.Pickers;
using Windows.System;

namespace Lintumi.App.Platform;

/// <summary>The windows of the app, made when they are first needed.</summary>
internal sealed class DesktopShell(SettingsFile settings) : IDesktopShell
{
    private MainWindow? _main;
    private SettingsWindow? _settings;

    /// <summary>The one to ask over: the last that was opened.</summary>
    public Window? Front { get; private set; }

    public void ShowMain()
    {
        if (_main is null)
        {
            _main = new MainWindow(settings);
            Follow(_main);
        }

        _main.Present();
    }

    public void ShowSettings(SettingsPane? pane)
    {
        if (_settings is null)
        {
            _settings = new SettingsWindow();
            _settings.Closed += (_, _) =>
            {
                _settings = null;
                Front = _main;
            };
            Follow(_settings);
        }

        _settings.Present(pane);
    }

    public void OpenLink(Uri url)
    {
        if (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp)
        {
            // Windows gets the text the Uri was made from: hand it the checked form.
            _ = Launcher.LaunchUriAsync(new Uri(url.AbsoluteUri));
        }
    }

    public void PlayCodeSound() => Native.PlaySoundFile(Path.Combine(AppContext.BaseDirectory, "Assets", "code.wav"));

    public async Task<string?> PickSavePathAsync(string fileName)
    {
        if (Front is not { } window)
        {
            return null;
        }

        var extension = Path.GetExtension(fileName);
        var picker = new FileSavePicker(window.AppWindow.Id)
        {
            SuggestedFileName = Path.GetFileNameWithoutExtension(fileName),
            SuggestedStartLocation = PickerLocationId.Downloads,
        };
        if (extension.Length > 1)
        {
            picker.FileTypeChoices.Add(extension[1..].ToUpperInvariant(), [extension]);
            picker.DefaultFileExtension = extension;
        }

        return (await picker.PickSaveFileAsync())?.Path;
    }

    /// <summary>The mark that a browser leaves on what it downloads.</summary>
    public void MarkAsReceived(string path)
    {
        try
        {
            File.WriteAllText(path + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Program.Log.Error("mark of the web", error); // A drive without room for it, such as a USB stick.
        }
    }

    /// <summary>Before the app quits.</summary>
    public void SavePlacement() => _main?.SavePlacement();

    private void Follow(Window window) => window.Activated += (_, e) =>
    {
        if (e.WindowActivationState != WindowActivationState.Deactivated)
        {
            Front = window;
        }
    };
}

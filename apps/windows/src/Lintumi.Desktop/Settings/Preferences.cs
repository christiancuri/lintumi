using System.Runtime.CompilerServices;
using Lintumi.Core;
using Lintumi.Desktop.Localization;
using Lintumi.Desktop.ViewModels;

namespace Lintumi.Desktop.Settings;

public enum AppTheme
{
    System,
    Light,
    Dark,
}

/// <summary>What the user chose, kept in the settings file.</summary>
public sealed class Preferences : ObservableObject
{
#if DEBUG
    public const string DefaultServer = "http://localhost:3100";
#else
    public const string DefaultServer = "https://lintumi.com";
#endif

    private readonly SettingsFile _file;
    private readonly Uri? _forcedServer;
    private bool _showsCodes;
    private bool _copiesCodes;
    private bool _clearsClipboard;
    private bool _marksRead;
    private bool _hidesFromSharing;
    private bool _checksForUpdates;
    private bool _playsSound;
    private bool _notifiesTexts;
    private bool _showsTextInNotifications;
    private bool _playsNotificationSound;
    private int _popupSeconds;
    private PopupPosition _position;
    private AppLanguage _language;
    private AppTheme _theme;
    private string? _customServer;

    /// <param name="file">Where the choices are kept.</param>
    /// <param name="strings">Follows the language.</param>
    /// <param name="forcedServer">From the command line of a test. It wins over the choice and is not stored.</param>
    public Preferences(SettingsFile file, Strings strings, Uri? forcedServer = null)
    {
        _file = file;
        _forcedServer = forcedServer;
        Strings = strings;
        _showsCodes = file.GetFlag("showsCodes") ?? true;
        _copiesCodes = file.GetFlag("copiesCodes") ?? false;
        _clearsClipboard = file.GetFlag("clearsClipboard") ?? true;
        _marksRead = file.GetFlag("marksRead") ?? true;
        _hidesFromSharing = file.GetFlag("hidesFromSharing") ?? true;
        _checksForUpdates = file.GetFlag("checksForUpdates") ?? true;
        _playsSound = file.GetFlag("playsSound") ?? true;
        _notifiesTexts = file.GetFlag("notifiesTexts") ?? true;
        _showsTextInNotifications = file.GetFlag("showsTextInNotifications") ?? true;
        _playsNotificationSound = file.GetFlag("playsNotificationSound") ?? true;
        _popupSeconds = file.GetNumber("popupSeconds") is { } seconds && PopupClock.Choices.Contains(seconds)
            ? seconds
            : (int)PopupClock.Duration.TotalSeconds;
        _position = Read("position", PopupPosition.TopRight);
        _theme = Read("theme", AppTheme.System);
        _language = Languages.Parse(file.GetText("language")) ?? AppLanguage.System;
        _customServer = file.GetText("server");
        strings.Use(_language);
    }

    public Strings Strings { get; }

    public bool ShowsCodes { get => _showsCodes; set => Keep(ref _showsCodes, value, "showsCodes"); }

    public bool CopiesCodes { get => _copiesCodes; set => Keep(ref _copiesCodes, value, "copiesCodes"); }

    public bool ClearsClipboard { get => _clearsClipboard; set => Keep(ref _clearsClipboard, value, "clearsClipboard"); }

    public bool MarksRead { get => _marksRead; set => Keep(ref _marksRead, value, "marksRead"); }

    public bool HidesFromSharing { get => _hidesFromSharing; set => Keep(ref _hidesFromSharing, value, "hidesFromSharing"); }

    public bool ChecksForUpdates { get => _checksForUpdates; set => Keep(ref _checksForUpdates, value, "checksForUpdates"); }

    public bool PlaysSound { get => _playsSound; set => Keep(ref _playsSound, value, "playsSound"); }

    /// <summary>Notifications of Windows for the texts without a card.</summary>
    public bool NotifiesTexts { get => _notifiesTexts; set => Keep(ref _notifiesTexts, value, "notifiesTexts"); }

    /// <summary>Off, they do not say who wrote either.</summary>
    public bool ShowsTextInNotifications
    {
        get => _showsTextInNotifications;
        set => Keep(ref _showsTextInNotifications, value, "showsTextInNotifications");
    }

    public bool PlaysNotificationSound { get => _playsNotificationSound; set => Keep(ref _playsNotificationSound, value, "playsNotificationSound"); }

    /// <summary>How long a card stays.</summary>
    public int PopupSeconds
    {
        get => _popupSeconds;
        set
        {
            if (Set(ref _popupSeconds, value))
            {
                _file.Set("popupSeconds", value);
            }
        }
    }

    public PopupPosition Position
    {
        get => _position;
        set
        {
            if (Set(ref _position, value))
            {
                _file.Set("position", value.ToString());
            }
        }
    }

    public AppTheme Theme
    {
        get => _theme;
        set
        {
            if (Set(ref _theme, value))
            {
                _file.Set("theme", value.ToString());
            }
        }
    }

    public AppLanguage Language
    {
        get => _language;
        set
        {
            if (Set(ref _language, value))
            {
                _file.Set("language", Languages.Name(value));
                Strings.Use(value);
            }
        }
    }

    /// <summary>Null means the server this build was made for.</summary>
    public string? CustomServer
    {
        get => _customServer;
        set
        {
            if (Set(ref _customServer, value))
            {
                _file.Set("server", value);
            }
        }
    }

    public Uri Server => _forcedServer ?? ServerUrl(_customServer) ?? new Uri(DefaultServer);

    /// <summary>Only https, except for a server on this very PC.</summary>
    public static Uri? ServerUrl(string? text) =>
        Uri.TryCreate(text?.Trim(), UriKind.Absolute, out var url) && url.Host.Length > 0 && url.UserInfo.Length == 0
            && (url.Scheme == Uri.UriSchemeHttps || (url.Scheme == Uri.UriSchemeHttp && url.IsLoopback))
            ? url
            : null;

    private void Keep(ref bool field, bool value, string key, [CallerMemberName] string? name = null)
    {
        if (Set(ref field, value, name))
        {
            _file.Set(key, value);
        }
    }

    private T Read<T>(string key, T initial)
        where T : struct, Enum =>
        Enum.TryParse<T>(_file.GetText(key), out var value) && Enum.IsDefined(value) ? value : initial;
}

using System.Diagnostics.CodeAnalysis;
using Lintumi.Core;
using Lintumi.Desktop;
using Lintumi.Desktop.Demo;
using Lintumi.Desktop.Notifications;
using Lintumi.Desktop.Popup;
using Lintumi.Desktop.Settings;

namespace Lintumi.App.Demo;

/// <summary>
/// Invented data, for screenshots and for working on the windows without a phone. Nothing here is real, and neither the
/// network nor the user's account and settings are touched. The arguments are in <see cref="LaunchOptions"/>.
/// </summary>
[SuppressMessage("Reliability", "CA1001", Justification = "The model closes the session.")]
internal sealed class DemoLauncher
{
    private readonly LaunchOptions _options;
    private readonly Preferences _preferences;
    private readonly DemoSession _session;
    private IPopup? _popup;

    public DemoLauncher(LaunchOptions options, Preferences preferences)
    {
        (_options, _preferences) = (options, preferences);
        // Off here, or the card would not be in the screenshot.
        preferences.HidesFromSharing = options.IsHiddenFromSharing;
        _session = new DemoSession(preferences.Strings.IsPortuguese, options.Window != "offline", options.Window is "failed" or "arrived-failed", TimeProvider.System);
    }

    public AppServices Services(IDesktopShell shell, IPopup popup, INotifications notifications, IClipboard clipboard)
    {
        _popup = popup;
        return new AppServices(
            _preferences, new AccountStore(new MemorySecretStore()), new DemoCodes(), popup, notifications, clipboard, shell, Program.Log.Error, TimeProvider.System);
    }

    public async Task ShowAsync(AppModel model, Action showPanel)
    {
        if (_options.Window == "link")
        {
            model.Start();
            model.ShowMain();
            return;
        }

        model.Email = "marina@example.com";
        model.Attach(_session);
        if (_options.Window == "refused")
        {
            _session.RefuseKey();
        }

        await Task.Delay(300);
        if (_options.Popup is { } popup)
        {
            ShowPopup(model, popup);
        }

        switch (_options.Window)
        {
            case null when _options.Popup is not null:
                break;
            case "settings":
                model.ShowSettings(SettingsPane.General);
                break;
            case "settings-codes":
                model.ShowSettings(SettingsPane.Codes);
                break;
            case "settings-notifications":
                model.ShowSettings(SettingsPane.Notifications);
                break;
            case "arrived" or "arrived-failed":
                // Without a window, as by the clock.
                _session.Receive("ms", "Running late, 10 minutes", "Vou atrasar 10 minutos");
                break;
            case "missed":
                _session.Miss();
                break;
            case "settings-phone":
                model.ShowSettings(SettingsPane.Phone);
                break;
            case "about":
                model.ShowSettings(SettingsPane.About);
                break;
            case "panel":
                showPanel();
                break;
            case "codes" or "contacts":
                model.Section = _options.Window == "codes" ? AppSection.Codes : AppSection.Contacts;
                model.ShowMain();
                model.Select("ba");
                break;
            case "new":
                model.WriteNew();
                break;
            case "code":
                model.ShowMain();
                model.Select("ba");
                break;
            default:
                model.ShowMain();
                model.Select("ms");
                if (_options.Window is "offline" or "failed" && model.Current is { } conversation)
                {
                    model.SetDraft(conversation, _preferences.Strings.IsPortuguese ? "Chego às 7" : "Leaving now");
                    await model.ReplyAsync(conversation);
                }

                break;
        }
    }

    private void ShowPopup(AppModel model, string kind)
    {
        string bank = model.Source("Banco Aurora", 1, DemoSession.LineId(1)), pixwave = model.Source("Pixwave", 2, DemoSession.LineId(2));
        PopupContent content = kind switch
        {
            "copied" => model.CopiedCard(bank),
            "link" => new PopupContent.Link(new Uri("https://example.com/"), pixwave),
            "waiting" => new PopupContent.Waiting(model.T.Format("Your phone is offline. The text to {0} goes out when it is back.", "Marina")),
            _ => new PopupContent.Code("482913", bank),
        };
        _popup!.Show(content, () => _popup.Show(model.CopiedCard(bank), duration: PopupContent.Glance));
    }

    /// <summary>A code of the right size. It links to nothing.</summary>
    private sealed class DemoCodes : ISessionSource
    {
        public ISession Open(Account account, Uri server) => throw new NotSupportedException();

        public Task<ShownCode> OfferAsync(Uri server, string deviceName, CancellationToken cancellation) => Task.FromResult(new ShownCode(
            new PairingLink(new string('A', 22), new string('B', 87), new byte[32]).Text, DateTimeOffset.MaxValue, _ => Task.FromResult<Account?>(null)));
    }
}

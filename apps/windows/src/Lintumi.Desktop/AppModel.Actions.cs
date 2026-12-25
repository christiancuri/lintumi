using System.Collections.ObjectModel;
using Lintumi.Core;
using Lintumi.Desktop.Popup;
using Lintumi.Desktop.Settings;

namespace Lintumi.Desktop;

// What the user does.
public sealed partial class AppModel
{
    /// <summary>The key of a text without a conversation, among the drafts and the SIMs.</summary>
    private const string New = "new";

    /// <summary>The server can wake a sleeping phone, so it gets some time before the app says that it is away.</summary>
    private static readonly TimeSpan WakeTime = TimeSpan.FromSeconds(12);

    private readonly Dictionary<string, string> _drafts = [];
    private readonly Dictionary<string, int> _simChoices = [];

    /// <summary>Who a new text goes to.</summary>
    public ObservableCollection<Person> Recipients { get; } = [];

    // Moving around

    public void Select(string id)
    {
        IsWritingNew = false;
        CopiedId = null;
        Selection = id;
        MarkSelectionRead();
    }

    public void Open(Conversation conversation)
    {
        Section = conversation.IsArchived ? AppSection.Archive : AppSection.Messages;
        Filter = InboxFilter.All;
        Query = "";
        _services.Shell.ShowMain();
        Select(conversation.Id);
    }

    public void Open(Person person)
    {
        if (Inbox.ConversationWith([person.Address]) is { } known)
        {
            Open(known);
        }
        else
        {
            WriteNew(person);
        }
    }

    public void ShowMain() => _services.Shell.ShowMain();

    public void ShowSettings(SettingsPane? pane = null) => _services.Shell.ShowSettings(pane);

    /// <summary>Before linking there is nobody to text: the window shows how to link.</summary>
    public void WriteNew(params Person[] people)
    {
        if (Phase == AppPhase.Linked)
        {
            Recipients.Clear();
            foreach (var person in people)
            {
                Recipients.Add(person);
            }

            IsWritingNew = true;
        }

        _services.Shell.ShowMain();
    }

    public void Search()
    {
        _services.Shell.ShowMain();
        SearchRequested?.Invoke(this, EventArgs.Empty);
    }

    // Reading

    public void MarkRead(string id) => _ = AttemptAsync(messaging => messaging.MarkReadAsync(id));

    /// <summary>Reading is what the user does in front of the window, not what happens behind it.</summary>
    private void MarkSelectionRead()
    {
        if (IsWindowActive && Current is { Unread: > 0 } current)
        {
            MarkRead(current.Id);
        }
    }

    // Texts

    /// <param name="conversation">Null for a new text.</param>
    public string Draft(Conversation? conversation) => _drafts.GetValueOrDefault(conversation?.Id ?? New, "");

    public void SetDraft(Conversation? conversation, string text) => _drafts[conversation?.Id ?? New] = text;

    /// <summary>The SIM a text goes out with. Null when there is nothing to choose.</summary>
    public int? Sim(Conversation? conversation) =>
        !Inbox.HasTwoSims ? null
        : _simChoices.TryGetValue(conversation?.Id ?? New, out var chosen) ? chosen
        : conversation?.Sim ?? 1;

    public void SwapSim(Conversation? conversation)
    {
        _simChoices[conversation?.Id ?? New] = Sim(conversation) == 1 ? 2 : 1;
        Raise(nameof(Sim));
    }

    public async Task ReplyAsync(Conversation conversation)
    {
        var body = Draft(conversation).Trim();
        if (body.Length == 0)
        {
            return;
        }

        PutDraft(conversation.Id, "");
        if (!await SendAsync(conversation.Addresses, body, Sim(conversation), conversation.Title))
        {
            GiveBack(conversation.Id, body);
        }
    }

    public async Task SendNewAsync()
    {
        var body = Draft(null).Trim();
        var people = Recipients.ToList();
        string[] addresses = [.. people.Select(person => person.Address)];
        if (body.Length == 0 || addresses.Length == 0)
        {
            return;
        }

        PutDraft(New, "");
        if (!await SendAsync(addresses, body, Sim(null), string.Join(", ", people.Select(person => person.Name))))
        {
            GiveBack(New, body);
            return;
        }

        Recipients.Clear();
        Section = AppSection.Messages;
        Filter = InboxFilter.All;
        // The next inbox has the conversation, if this one does not.
        Selection = Inbox.ConversationWith(addresses)?.Id ?? "new:" + string.Join(',', addresses.Order(StringComparer.Ordinal));
        IsWritingNew = false;
    }

    public async Task RetryAsync(ChatItem item)
    {
        if (Inbox.Conversation(item.ConversationId) is { } conversation)
        {
            await AttemptAsync(async messaging =>
            {
                await messaging.SendAsync(conversation.Addresses, item.Body, item.Sim);
                if (item.CommandId is { } command)
                {
                    await messaging.DismissAsync(command);
                }
            });
        }
    }

    public void Cancel(ChatItem item)
    {
        if (item.CommandId is { } command)
        {
            _ = AttemptAsync(messaging => messaging.CancelAsync(command));
        }
    }

    public void Remove(ChatItem item)
    {
        if (item.CommandId is { } command)
        {
            _ = AttemptAsync(messaging => messaging.DismissAsync(command));
        }
    }

    public void SetArchived(bool isArchived, Conversation conversation)
    {
        if (Selection == conversation.Id)
        {
            Selection = null;
        }

        _ = AttemptAsync(messaging => messaging.SetArchivedAsync(isArchived, conversation.Id));
    }

    public Task ConfirmAsync(Confirmation confirmation) => confirmation switch
    {
        Confirmation.DeleteConversation(var id) => AttemptAsync(messaging => messaging.DeleteConversationAsync(id)),
        Confirmation.DeleteMessage(var id) => AttemptAsync(messaging => messaging.DeleteMessageAsync(id)),
        _ => UnlinkAsync(),
    };

    // Copying

    public bool CopyCode(ChatItem item)
    {
        if (item.Code is not { } code)
        {
            return false;
        }

        if (!Copying(() => _codes.Copy(code, Preferences.ClearsClipboard)))
        {
            return false;
        }

        CopiedId = item.Id;
        if (Preferences.MarksRead && item.IsUnread)
        {
            MarkRead(item.ConversationId);
        }

        return true;
    }

    public void CopyText(string text) => Copying(() => _services.Clipboard.SetText(text));

    /// <summary>Before the app or Windows goes away: a code does not outlive them on the clipboard.</summary>
    public void ClearCode() => _codes.ClearNow();

    private void PlaySound()
    {
        if (Preferences.PlaysSound)
        {
            _services.Shell.PlayCodeSound();
        }
    }

    /// <summary>The real card with a made-up code. Its button copies nothing.</summary>
    public void TryPopup()
    {
        var source = Source(T["Example"], 1);
        PlaySound();
        _services.Popup.Show(
            new PopupContent.Code("123456", source), () => _services.Popup.Show(CopiedCard(source), duration: PopupContent.Glance));
    }

    // Files

    /// <summary>Null when it cannot be had now.</summary>
    public async Task<byte[]?> LoadAsync(Attachment attachment)
    {
        if (_session is not { } session)
        {
            return null;
        }

        try
        {
            return await session.AttachmentAsync(attachment.Id);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _services.LogError("attachment", error);
            return null;
        }
    }

    public Task SaveAsync(Attachment attachment) => AttemptAsync(async messaging =>
    {
        var data = await messaging.AttachmentAsync(attachment.Id);
        if (await _services.Shell.PickSavePathAsync(FileNames.Safe(attachment.Name, T["File"])) is { } path)
        {
            await File.WriteAllBytesAsync(path, data);
            _services.Shell.MarkAsReceived(path);
        }
    });

    private async Task<bool> SendAsync(IReadOnlyList<string> addresses, string body, int? sim, string name)
    {
        string? command = null;
        if (!await AttemptAsync(async messaging => command = await messaging.SendAsync(addresses, body, sim)))
        {
            return false;
        }

        _ = Quietly("waiting", WarnIfWaitingAsync(command!, name));
        return true;
    }

    private async Task WarnIfWaitingAsync(string command, string name)
    {
        await Task.Delay(WakeTime, _services.Time, _stopped.Token);
        var item = Inbox.Conversations.SelectMany(conversation => conversation.Items).FirstOrDefault(item => item.CommandId == command);
        if (item?.Delivery?.State == DeliveryState.WaitingPhone && Phone is { Online: false })
        {
            _services.Popup.Show(
                new PopupContent.Waiting(T.Format("Your phone is offline. The text to {0} goes out when it is back.", name)));
        }
    }

    private bool Copying(Action copy)
    {
        try
        {
            copy();
            return true;
        }
        catch (ClipboardBusyException)
        {
            Notice = T["Something went wrong. Try again."];
            return false;
        }
    }

    /// <summary>What was typed meanwhile stays.</summary>
    private void GiveBack(string key, string body)
    {
        if (_drafts.GetValueOrDefault(key, "").Length == 0)
        {
            PutDraft(key, body);
        }
    }

    private void PutDraft(string key, string text)
    {
        _drafts[key] = text;
        Raise(nameof(Draft));
    }

    /// <summary>Runs something that the phone or the server may refuse, and says so.</summary>
    private async Task<bool> AttemptAsync(Func<IMessaging, Task> work)
    {
        if (_session is not { } session)
        {
            return false;
        }

        try
        {
            await work(session);
            return true;
        }
        catch (Exception error) when (IsNetwork(error))
        {
            Notice = T["No connection to the server. Check your internet and try again."];
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _services.LogError("action failed", error);
            Notice = T["Something went wrong. Try again."];
        }

        return false;
    }
}

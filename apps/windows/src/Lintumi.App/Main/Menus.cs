using Lintumi.App.Controls;
using Lintumi.Core;
using Lintumi.Desktop;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

namespace Lintumi.App.Main;

/// <summary>What can be done with a conversation or a text.</summary>
internal static class Menus
{
    public static MenuFlyout Conversation(AppModel model, Conversation conversation)
    {
        var t = model.T;
        var menu = new MenuFlyout();
        if (conversation.Unread > 0)
        {
            Add(menu, t["Mark as read"], () => model.MarkRead(conversation.Id));
        }

        Add(menu, t[conversation.IsArchived ? "Move to messages" : "Archive conversation"], () => model.SetArchived(!conversation.IsArchived, conversation));
        if (conversation is { IsGroup: false, Addresses: [var address, ..] })
        {
            Add(menu, t["Copy number"], () => model.CopyText(address));
        }

        menu.Items.Add(new MenuFlyoutSeparator());
        Add(menu, t["Delete conversation…"], () => model.Confirmation = new Confirmation.DeleteConversation(conversation.Id), !conversation.IsDeleting);
        return menu;
    }

    public static MenuFlyout Text(AppModel model, ChatItem item)
    {
        var t = model.T;
        var menu = new MenuFlyout();
        if (item.Body.Length > 0)
        {
            Add(menu, t["Copy text"], () => model.CopyText(item.Body));
        }

        if (item.Code is not null)
        {
            Add(menu, t["Copy code"], () => model.CopyCode(item));
        }

        foreach (var attachment in item.Attachments)
        {
            Add(menu, t["Save…"], () => _ = model.SaveAsync(attachment));
        }

        if (item.CommandId is null)
        {
            if (menu.Items.Count > 0)
            {
                menu.Items.Add(new MenuFlyoutSeparator());
            }

            Add(menu, t["Delete text…"], () => model.Confirmation = new Confirmation.DeleteMessage(item.Id), !item.IsDeleting);
        }

        return menu;
    }

    /// <summary>The lines in the phone that a text can go out with.</summary>
    /// <param name="conversation">Null for a new text.</param>
    public static MenuFlyout Lines(AppModel model, Conversation? conversation)
    {
        var menu = new MenuFlyout();
        var chosen = model.Line(conversation);
        foreach (var line in model.LineChoices)
        {
            var (name, number) = (model.Inbox.NameOf(line), Addresses.Format(line.Number ?? ""));
            var item = new RadioMenuFlyoutItem
            {
                Text = name,
                Icon = new SimMark(line.Color),
                IsChecked = line.Id == chosen?.Id,
                KeyboardAcceleratorTextOverride = number, // The quiet column at the right.
            };
            AutomationProperties.SetName(item, number.Length == 0 ? name : $"{name}, {number}");
            item.Click += (_, _) => model.Choose(line, conversation);
            menu.Items.Add(item);
        }

        return menu;
    }

    /// <summary>At the pointer, or by the element when the keyboard asked.</summary>
    public static void ShowFor(this MenuFlyout menu, ContextRequestedEventArgs request, FrameworkElement element)
    {
        request.Handled = true;
        if (request.TryGetPosition(element, out var point))
        {
            menu.ShowAt(element, new FlyoutShowOptions { Position = point });
        }
        else
        {
            menu.ShowAt(element);
        }
    }

    private static void Add(MenuFlyout menu, string text, Action action, bool isEnabled = true)
    {
        var item = new MenuFlyoutItem { Text = text, IsEnabled = isEnabled };
        item.Click += (_, _) => action();
        menu.Items.Add(item);
    }
}

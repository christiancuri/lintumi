using Lintumi.App.Controls;
using Lintumi.Core;
using Lintumi.Desktop;
using Lintumi.Desktop.Rows;
using Lintumi.Desktop.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Lintumi.App.Main;

/// <summary>The open conversation.</summary>
public sealed partial class ThreadPane : UserControl
{
    private readonly AppModel _model = App.Model;
    private readonly RowBuilder _builder = new(App.Model);
    private RowCollection _rows = [];
    private string? _shown;

    public ThreadPane()
    {
        InitializeComponent();
        Follow.While(this, _model, _ => Show());
    }

    private void Show()
    {
        if (_model.Current is not { } conversation)
        {
            return; // The page shows something else.
        }

        var t = _model.T;
        Circle.Show(Avatar.For(conversation));
        Title.Text = conversation.Title;
        Subtitle.Text = _builder.Subtitle(conversation);
        Subtitle.Visibility = Look.ShownIf(Subtitle.Text.Length > 0);
        ArchiveIcon.Text = conversation.IsArchived ? Glyphs.Unarchive : Glyphs.Archive;
        Look.Name(ArchiveButton, t[conversation.IsArchived ? "Move to messages" : "Archive conversation"]);
        Look.Name(MoreButton, t["More"]);
        AutomationProperties.SetName(List, conversation.Title);
        Composer.Visibility = Look.ShownIf(conversation.CanReply);
        NoReplies.Visibility = Look.ShownIf(!conversation.CanReply);
        NoRepliesText.Text = t["This sender does not take replies."];
        if (conversation.CanReply)
        {
            Composer.Show(conversation, conversation.IsGroup ? t["Text the group"] : t.Format("Text {0}", conversation.Title));
        }

        ShowRows(conversation);
    }

    private void ShowRows(Conversation conversation)
    {
        var isOther = _shown != conversation.Id;
        var last = _rows.LastOrDefault()?.Id;
        if (isOther)
        {
            _shown = conversation.Id;
            _rows = [];
        }

        _rows.Update(_builder.Thread(conversation));
        if (isOther)
        {
            List.ItemsSource = _rows;
        }

        // A text of the user goes to the end from wherever the list was. One that comes in moves it only when it was there.
        if (isOther || (last != _rows.LastOrDefault()?.Id && conversation.Last is { IsIncoming: false }))
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (_rows.LastOrDefault() is { } row)
                {
                    List.ScrollIntoView(row, ScrollIntoViewAlignment.Leading);
                }
            });
        }
    }

    private void OnContainerChanging(ListViewBase sender, ContainerContentChangingEventArgs e)
    {
        if (!e.InRecycleQueue && e.Item is Row row)
        {
            AutomationProperties.SetName(e.ItemContainer, row.Content switch
            {
                BubbleRow bubble => bubble.Label,
                DayRow day => day.Text,
                CodeCardRow card => card.Line is null ? card.Code : $"{card.Code}, {_model.T.Format("SIM: {0}", card.Line.Name)}",
                _ => "",
            });
        }
    }

    private void OnArchive(object sender, RoutedEventArgs e)
    {
        if (_model.Current is { } conversation)
        {
            _model.SetArchived(!conversation.IsArchived, conversation);
        }
    }

    private void OnMore(object sender, RoutedEventArgs e)
    {
        if (_model.Current is { } conversation)
        {
            Menus.Conversation(_model, conversation).ShowAt(MoreButton);
        }
    }

    private void OnSending(object? sender, EventArgs e)
    {
        if (_model.Current is { } conversation)
        {
            _ = _model.ReplyAsync(conversation);
        }
    }
}

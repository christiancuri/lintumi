using Lintumi.App.Controls;
using Lintumi.Core;
using Lintumi.Desktop;
using Lintumi.Desktop.Rows;
using Lintumi.Desktop.Settings;
using Lintumi.Desktop.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Lintumi.App.Main;

/// <summary>The second column: conversations, codes or contacts, with the search over them.</summary>
public sealed partial class ListPane : UserControl
{
    private readonly AppModel _model = App.Model;
    private readonly RowBuilder _builder = new(App.Model);
    private RowCollection _rows = [];
    private AppSection? _shown;
    private bool _isShowing;

    public ListPane()
    {
        InitializeComponent();
        (AllFilter.Tag, UnreadFilter.Tag, PeopleFilter.Tag, CodesFilter.Tag) = (InboxFilter.All, InboxFilter.Unread, InboxFilter.People, InboxFilter.Codes);
        Follow.While(this, _model, Show);
        Loaded += (_, _) => _model.SearchRequested += OnSearchRequested;
        Unloaded += (_, _) => _model.SearchRequested -= OnSearchRequested;
    }

    private bool HasConversations => _model.Section is AppSection.Messages or AppSection.Archive;

    private void Show(string? change)
    {
        if (change is null or nameof(AppModel.Section))
        {
            ShowTexts();
        }

        if (change is null or nameof(AppModel.IsKeyRefused))
        {
            KeyBanner.Visibility = Look.ShownIf(_model.IsKeyRefused);
            if (_model.IsKeyRefused && change is not null)
            {
                Look.Announce(KeyText);
            }
        }

        if (change is null or nameof(AppModel.Filter))
        {
            foreach (var filter in new[] { AllFilter, UnreadFilter, PeopleFilter, CodesFilter })
            {
                filter.IsChecked = (InboxFilter)filter.Tag == _model.Filter;
            }
        }

        if (change is null or nameof(AppModel.Query))
        {
            if (SearchBox.Text != _model.Query)
            {
                SearchBox.Text = _model.Query;
            }

            SearchHint.Visibility = Look.ShownIf(_model.Query.Length == 0);
            ClearButton.Visibility = Look.ShownIf(_model.Query.Length > 0);
        }

        if (change is null or nameof(AppModel.Section) or nameof(AppModel.Filter) or nameof(AppModel.Query) or nameof(AppModel.Inbox) or nameof(AppModel.CopiedId))
        {
            ShowRows();
        }
        else if (change is nameof(AppModel.Selection) or nameof(AppModel.IsWritingNew))
        {
            ShowSelection();
        }
    }

    private void ShowTexts()
    {
        var t = _model.T;
        Title.Text = t[_model.Section switch
        {
            AppSection.Messages => "Messages",
            AppSection.Codes => "Codes",
            AppSection.Contacts => "Contacts",
            _ => "Archive",
        }];
        NewText.Text = t["New text"];
        AutomationProperties.SetName(NewButton, t["New text"]);
        SearchBox.PlaceholderText = t["Search people and texts"];
        AutomationProperties.SetName(SearchBox, t["Search people and texts"]);
        Look.Name(ClearButton, t["Clear search"]);
        AutomationProperties.SetName(List, Title.Text);
        Filters.Visibility = Look.ShownIf(_model.Section == AppSection.Messages);
        AllFilter.Content = t["All"];
        UnreadFilter.Content = t["Unread"];
        PeopleFilter.Content = t["People"];
        CodesFilter.Content = t["Codes"];
        KeyText.Text = t["This PC got a new key that may not be from your phone, and did not use it. Unlink this PC and link it again."];
        KeyButton.Content = t["Open settings"];
    }

    private void ShowRows()
    {
        _isShowing = true;
        if (_shown != _model.Section)
        {
            _shown = _model.Section;
            _rows = [];
            List.Padding = new Thickness(10, _model.Section == AppSection.Messages ? 0 : 8, 10, 12);
            List.ItemContainerStyle = Look.Style(_model.Section == AppSection.Codes ? "CodeListRow" : "ListRow");
            List.SelectionMode = HasConversations ? ListViewSelectionMode.Single : ListViewSelectionMode.None;
            List.ItemsSource = _rows;
        }

        _rows.Update(_builder.List(DateTimeOffset.UtcNow));
        for (var index = 0; index < _rows.Count; index++)
        {
            NameContainer(List.ContainerFromIndex(index) as ListViewItem, _rows[index]);
        }

        Empty.Text = _model.T[_model.Query.Length == 0 ? "Nothing here" : "No texts match."];
        Empty.Visibility = Look.ShownIf(_rows.Count == 0);
        _isShowing = false;
        ShowSelection();
    }

    private void ShowSelection()
    {
        _isShowing = true;
        if (HasConversations)
        {
            List.SelectedItem = _model.IsWritingNew ? null : _rows.FirstOrDefault(row => row.Id == _model.Selection);
        }

        _isShowing = false;
    }

    private static void NameContainer(ListViewItem? container, Row row)
    {
        if (container is not null)
        {
            AutomationProperties.SetName(container, NameOf(row));
        }
    }

    private static string NameOf(Row row) => row.Content switch
    {
        ConversationRow conversation => conversation.Label,
        CodeRow code => $"{code.Caption}, {code.Code}",
        PersonRow person => $"{person.Name}, {person.Number}",
        _ => "",
    };

    private void OnContainerChanging(ListViewBase sender, ContainerContentChangingEventArgs e)
    {
        if (!e.InRecycleQueue && e.Item is Row row)
        {
            NameContainer(e.ItemContainer as ListViewItem, row);
        }
    }

    private void OnSearchRequested(object? sender, EventArgs e) => SearchBox.Focus(FocusState.Keyboard);

    private void OnNew(object sender, RoutedEventArgs e) => _model.WriteNew();

    private void OnClear(object sender, RoutedEventArgs e)
    {
        _model.Query = "";
        SearchBox.Focus(FocusState.Programmatic);
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => _model.Query = SearchBox.Text;

    private void OnSearchKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape && _model.Query.Length > 0)
        {
            _model.Query = "";
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.Down && _rows.Count > 0)
        {
            (List.ContainerFromIndex(0) as Control)?.Focus(FocusState.Keyboard);
            e.Handled = true;
        }
    }

    private void OnFilter(object sender, RoutedEventArgs e) => _model.Filter = (InboxFilter)((FrameworkElement)sender).Tag;

    private void OnKeySettings(object sender, RoutedEventArgs e) => _model.ShowSettings(SettingsPane.Phone);

    private void OnItemClick(object sender, ItemClickEventArgs e)
    {
        switch ((e.ClickedItem as Row)?.Content)
        {
            case ConversationRow conversation:
                _model.Select(conversation.Id);
                break;
            case CodeRow code:
                _model.Select(code.ConversationId);
                break;
            case PersonRow person:
                _model.Open(person.Person);
                break;
        }
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isShowing && List.SelectedItem is Row { Content: ConversationRow conversation } && conversation.Id != _model.Selection)
        {
            _model.Select(conversation.Id);
        }
    }

    private void OnContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        var row = e.OriginalSource is ListViewItem item ? List.ItemFromContainer(item) : (e.OriginalSource as FrameworkElement)?.DataContext;
        if (row is Row { Content: ConversationRow content } && _model.Inbox.Conversation(content.Id) is { } conversation)
        {
            Menus.Conversation(_model, conversation).ShowFor(e, (FrameworkElement)e.OriginalSource);
        }
    }
}

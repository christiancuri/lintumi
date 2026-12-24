using System.Collections.Specialized;
using Lintumi.App.Controls;
using Lintumi.Core;
using Lintumi.Desktop;
using Lintumi.Desktop.Rows;
using Lintumi.Desktop.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Lintumi.App.Main;

/// <summary>A text to somebody without an open conversation: people first, then the words.</summary>
public sealed partial class NewTextPane : UserControl
{
    private readonly AppModel _model = App.Model;
    private readonly NewTextModel _new = new(App.Model);
    private readonly RowCollection _rows = [];

    public NewTextPane()
    {
        InitializeComponent();
        List.ItemsSource = _rows;
        Follow.While(this, _model, _ => Show());
        Loaded += (_, _) =>
        {
            _model.Recipients.CollectionChanged += OnRecipientsChanged;
            ShowRecipients();
            if (_model.Recipients.Count == 0)
            {
                Box.Focus(FocusState.Programmatic);
            }
            else
            {
                Composer.FocusBox();
            }
        };
        Unloaded += (_, _) => _model.Recipients.CollectionChanged -= OnRecipientsChanged;
    }

    private void Show()
    {
        var t = _model.T;
        Title.Text = t["New text"];
        CancelButton.Content = t["Cancel"];
        ToLabel.Text = t["To"];
        Box.PlaceholderText = t["Name or number"];
        AutomationProperties.SetName(Box, t["Name or number"]);
        AutomationProperties.SetName(List, t["Contacts"]);
        Composer.Show(null, t["Message"]);
        ShowSuggestions();
    }

    private void ShowSuggestions()
    {
        _rows.Update(_new.Suggestions);
        var number = _new.Number;
        NumberButton.Visibility = Look.ShownIf(number is not null);
        NumberText.Text = number is null ? "" : _model.T.Format("Text {0}", number.Name);
        AutomationProperties.SetName(NumberButton, NumberText.Text);
    }

    private void ShowRecipients()
    {
        while (People.Children.Count > 1)
        {
            People.Children.RemoveAt(0);
        }

        foreach (var person in _model.Recipients)
        {
            var chip = new Button { Style = Look.Style("ChipButton"), Tag = person };
            var name = new TextBlock { Text = person.Name, Style = Look.Style("PlainText"), MaxWidth = 220 };
            var cross = new TextBlock { Text = Glyphs.Close, Style = Look.Style("IconText"), FontSize = 13 };
            chip.Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Children = { name, cross } };
            chip.Click += (_, _) => _model.Recipients.Remove(person);
            Look.Name(chip, _model.T.Format("Remove {0}", person.Name));
            People.Children.Insert(People.Children.Count - 1, chip);
        }

        ShowSuggestions();
    }

    private void Add(Person person)
    {
        _new.Add(person);
        Box.Text = "";
        Box.Focus(FocusState.Programmatic);
    }

    private void OnRecipientsChanged(object? sender, NotifyCollectionChangedEventArgs e) => ShowRecipients();

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        _new.Typed = Box.Text;
        ShowSuggestions();
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Enter:
                _new.AddTyped();
                Box.Text = _new.Typed;
                e.Handled = true;
                break;
            case VirtualKey.Down:
                (NumberButton.Visibility == Visibility.Visible ? NumberButton : List.ContainerFromIndex(0) as Control)?.Focus(FocusState.Keyboard);
                e.Handled = true;
                break;
            case VirtualKey.Back when Box.Text.Length == 0 && _model.Recipients.Count > 0:
                _model.Recipients.RemoveAt(_model.Recipients.Count - 1);
                break;
        }
    }

    private void OnContainerChanging(ListViewBase sender, ContainerContentChangingEventArgs e)
    {
        if (!e.InRecycleQueue && e.Item is Row { Content: PersonRow person })
        {
            AutomationProperties.SetName(e.ItemContainer, $"{person.Name}, {person.Number}");
        }
    }

    private void OnItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is Row { Content: PersonRow row })
        {
            Add(row.Person);
        }
    }

    private void OnNumber(object sender, RoutedEventArgs e)
    {
        if (_new.Number is { } number)
        {
            Add(number);
        }
    }

    private void OnCancel(object sender, RoutedEventArgs e) => _model.IsWritingNew = false;

    private void OnSending(object? sender, EventArgs e)
    {
        var sending = _new.SendAsync();
        Box.Text = _new.Typed;
        _ = sending;
    }
}

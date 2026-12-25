using Lintumi.App.Controls;
using Lintumi.Core;
using Lintumi.Desktop.Rows;
using Lintumi.Desktop.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Lintumi.App.Main;

/// <summary>One text, with its pictures and files and where it is on its way.</summary>
public sealed partial class BubbleRowView : RowView
{
    private const double OtherSide = 60;

    private readonly List<Button> _offerButtons = [];
    private ValueList<LineOffer> _offers = [];
    private ChatItem? _item;

    public BubbleRowView()
    {
        InitializeComponent();
        // Without its own menu for the selection: the text has ours.
        Body.ContextFlyout = null;
    }

    protected override void Show(RowContent content)
    {
        var row = (BubbleRow)content;
        var (item, t) = (row.Item, App.Model.T);
        var side = item.IsIncoming ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        Line.HorizontalAlignment = side;
        Line.Margin = item.IsIncoming ? new Thickness(0, 3, OtherSide, 3) : new Thickness(OtherSide, 3, 0, 3);
        Line.Opacity = item.IsDeleting ? 0.45 : row.Problem == Problem.Waiting ? 0.8 : 1;

        Sender.Text = row.Sender ?? "";
        Sender.Visibility = Look.ShownIf(row.Sender is not null);
        if (_item is null || _item.Id != item.Id || !_item.Attachments.Equals(item.Attachments))
        {
            Attachments.Children.Clear();
            foreach (var attachment in item.Attachments)
            {
                Attachments.Children.Add(new AttachmentView(attachment) { HorizontalAlignment = side });
            }
        }

        _item = item;
        Attachments.Visibility = Look.ShownIf(item.Attachments.Count > 0);
        Bubble.HorizontalAlignment = side;
        Bubble.Style = (Style)Resources[item.IsIncoming ? "InBubble" : "OutBubble"];
        Bubble.Visibility = Look.ShownIf(item.Body.Length > 0);
        Body.Style = (Style)Resources[item.IsIncoming ? "InText" : "OutText"];
        Body.Text = item.Body;
        ToolTipService.SetToolTip(Bubble, row.Date);

        LineRow.HorizontalAlignment = side;
        LineRow.Visibility = Look.ShownIf(row.Line is not null);
        if (row.Line is { } line)
        {
            LineMark.Show(line.Color);
            LineName.Text = line.Name;
        }

        var isProblem = row.Problem == Problem.Attention;
        Status.HorizontalAlignment = side;
        Status.Visibility = Look.ShownIf(row.Caption is not null);
        StatusIcon.Style = (Style)Resources[isProblem ? "ProblemIcon" : "QuietIcon"];
        StatusIcon.Text = isProblem ? Glyphs.Alert : Glyphs.Clock;
        StatusIcon.Visibility = Look.ShownIf(row.Problem != Problem.None);
        Caption.Style = (Style)Resources[isProblem ? "ProblemText" : "QuietText"];
        Caption.Text = row.Caption ?? "";
        Show(RetryButton, t["Try again"], row.CanRetry);
        ShowOffers(row.Offers);
        Show(RemoveButton, t["Remove"], row.CanRemove);
        Show(CancelButton, t["Cancel"], row.CanCancel);
    }

    /// <summary>"Send with" another line, beside "Try again".</summary>
    private void ShowOffers(ValueList<LineOffer> offers)
    {
        if (offers.Equals(_offers))
        {
            return; // The keyboard may be on one of them.
        }

        _offers = offers;
        _offerButtons.ForEach(button => Status.Children.Remove(button));
        _offerButtons.Clear();
        foreach (var offer in offers)
        {
            var button = new Button { Content = offer.Text, Style = (Style)Resources["SmallLink"] };
            button.Click += (_, _) => _ = App.Model.RetryAsync(_item!, offer.Line);
            _offerButtons.Add(button);
            Status.Children.Insert(Status.Children.IndexOf(RetryButton) + _offerButtons.Count, button);
        }
    }

    private static void Show(Button button, string text, bool isShown)
    {
        button.Content = text;
        button.Visibility = Look.ShownIf(isShown);
    }

    private void OnRetry(object sender, RoutedEventArgs e) => _ = App.Model.RetryAsync(_item!);

    private void OnRemove(object sender, RoutedEventArgs e) => App.Model.Remove(_item!);

    private void OnCancel(object sender, RoutedEventArgs e) => App.Model.Cancel(_item!);

    private void OnContextRequested(UIElement sender, ContextRequestedEventArgs e)
    {
        if (_item is { } item)
        {
            Menus.Text(App.Model, item).ShowFor(e, this);
        }
    }
}

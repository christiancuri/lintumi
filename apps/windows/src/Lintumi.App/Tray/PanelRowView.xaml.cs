using Lintumi.App.Controls;
using Lintumi.Desktop.Rows;
using Lintumi.Desktop.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;

namespace Lintumi.App.Tray;

/// <summary>A conversation in the panel.</summary>
public sealed partial class PanelRowView : RowView
{
    private readonly PanelWindow _panel;

    public PanelRowView(PanelWindow panel)
    {
        _panel = panel;
        InitializeComponent();
    }

    protected override void Show(RowContent content)
    {
        var row = (ConversationRow)content;
        Circle.Show(row.Avatar);
        Title.Text = row.Title;
        LineMark.Show(row.Line);
        Date.Text = row.Date;
        Preview.Text = row.Preview;
        AutomationProperties.SetName(Line, row.Label);
    }

    private void OnClick(object sender, RoutedEventArgs e) => _panel.Open(((Row)Row!).Id);
}

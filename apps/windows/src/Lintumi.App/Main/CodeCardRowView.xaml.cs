using Lintumi.App.Controls;
using Lintumi.Desktop.Rows;
using Lintumi.Desktop.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;

namespace Lintumi.App.Main;

public sealed partial class CodeCardRowView : RowView
{
    private CodeCardRow? _row;

    public CodeCardRowView() => InitializeComponent();

    protected override void Show(RowContent content)
    {
        var wasCopied = _row is { IsCopied: true };
        _row = (CodeCardRow)content;
        Code.Text = _row.Code;
        LineRow.Visibility = Look.ShownIf(_row.Line is not null);
        if (_row.Line is { } line)
        {
            LineMark.Show(line.Color);
            LineName.Text = line.Name;
        }

        CopyIcon.Text = _row.IsCopied ? Glyphs.Check : Glyphs.Copy;
        CopyText.Text = App.Model.T[_row.IsCopied ? "Copied" : "Copy code"];
        AutomationProperties.SetName(CopyButton, CopyText.Text);
        if (_row.IsCopied && !wasCopied)
        {
            Look.Announce(CopyText);
        }
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (_row is { } row)
        {
            App.Model.CopyCode(row.Item);
        }
    }
}

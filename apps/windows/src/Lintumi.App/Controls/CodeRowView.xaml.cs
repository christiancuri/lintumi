using Lintumi.Desktop.Rows;
using Lintumi.Desktop.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Lintumi.App.Controls;

/// <summary>One code on orange, with its sender and a copy button: the tray panel and the list of codes.</summary>
public sealed partial class CodeRowView : RowView
{
    public CodeRowView() => InitializeComponent();

    protected override void Show(RowContent content)
    {
        var row = (CodeRow)content;
        Caption.Text = row.Caption;
        Code.Text = row.Code;
        CopyIcon.Text = row.IsCopied ? Glyphs.Check : Glyphs.Copy;
        AutomationProperties.SetName(CopyButton, row.CopyLabel);
        ToolTipService.SetToolTip(CopyButton, App.Model.T[row.IsCopied ? "Copied" : "Copy code"]);
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (Row is Row { Content: CodeRow row } && App.Model.Inbox.Conversation(row.ConversationId)?.Items.FirstOrDefault(item => item.Id == row.Id) is { } item)
        {
            App.Model.CopyCode(item);
        }
    }
}

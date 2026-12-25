using Lintumi.App.Controls;
using Lintumi.Desktop.Rows;
using Lintumi.Desktop.ViewModels;

namespace Lintumi.App.Main;

public sealed partial class ConversationRowView : RowView
{
    public ConversationRowView() => InitializeComponent();

    protected override void Show(RowContent content)
    {
        var row = (ConversationRow)content;
        Circle.Show(row.Avatar);
        Title.Style = Look.Style(row.IsUnread ? "SemiboldText" : "MediumText");
        Title.Text = row.Title;
        LineMark.Show(row.Line);
        Date.Text = UnreadDate.Text = row.Date;
        Date.Visibility = Look.ShownIf(!row.IsUnread);
        UnreadDate.Visibility = Look.ShownIf(row.IsUnread);
        ProblemIcon.Text = row.Problem == Problem.Attention ? Glyphs.Alert : Glyphs.Clock;
        ProblemIcon.Visibility = Look.ShownIf(row.Problem != Problem.None);
        Preview.Text = row.Preview;
        Code.Text = row.Code ?? "";
        CodeBox.Visibility = Look.ShownIf(row.Code is not null);
        Line.Opacity = row.IsDeleting ? 0.45 : 1;
    }
}

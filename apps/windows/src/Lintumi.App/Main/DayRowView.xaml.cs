using Lintumi.App.Controls;
using Lintumi.Desktop.Rows;
using Lintumi.Desktop.ViewModels;

namespace Lintumi.App.Main;

public sealed partial class DayRowView : RowView
{
    public DayRowView() => InitializeComponent();

    protected override void Show(RowContent content) => Day.Text = ((DayRow)content).Text;
}

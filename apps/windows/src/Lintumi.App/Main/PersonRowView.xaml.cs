using Lintumi.App.Controls;
using Lintumi.Desktop.Rows;
using Lintumi.Desktop.ViewModels;

namespace Lintumi.App.Main;

public sealed partial class PersonRowView : RowView
{
    public PersonRowView() => InitializeComponent();

    protected override void Show(RowContent content)
    {
        var row = (PersonRow)content;
        Circle.Show(row.Avatar);
        PersonName.Text = row.Name;
        Number.Text = row.Number;
    }
}

using System.Globalization;
using Lintumi.App.Controls;
using Lintumi.Desktop;
using Lintumi.Desktop.Rows;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Lintumi.App.Main;

public sealed partial class NavPane : UserControl
{
    private readonly AppModel _model = App.Model;
    private readonly RowBuilder _rows = new(App.Model);

    public NavPane()
    {
        InitializeComponent();
        Follow.While(this, _model, _ => Show());
    }

    private void Show()
    {
        var t = _model.T;
        AutomationProperties.SetName(Sections, "lintumi");
        Show(MessagesItem, MessagesTitle, MessagesCount, AppSection.Messages, t["Messages"], _model.Inbox.Unread);
        Show(CodesItem, CodesTitle, CodesCount, AppSection.Codes, t["Codes"], _rows.RecentCodeCount(DateTimeOffset.UtcNow));
        Show(ContactsItem, ContactsTitle, ContactsCount, AppSection.Contacts, t["Contacts"], 0);
        Show(ArchiveItem, ArchiveTitle, ArchiveCount, AppSection.Archive, t["Archive"], 0);
        PhoneIcon.Text = _model.IsConnected ? Glyphs.Phone : Glyphs.Offline;
        PhoneIcon.Style = (Style)Resources[_model.IsPhoneUp ? "UpIcon" : "DownIcon"];
        PhoneCard.Style = (Style)Resources[_model.IsPhoneUp ? "UpCard" : "DownCard"];
        PhoneTitle.Text = _model.PhoneTitle;
        PhoneDetail.Text = _model.PhoneDetail;
    }

    private void Show(RadioButton item, TextBlock title, TextBlock count, AppSection section, string name, int number)
    {
        title.Text = name;
        count.Text = number > 0 ? number.ToString(CultureInfo.InvariantCulture) : "";
        AutomationProperties.SetName(item, number > 0 ? $"{name}, {number}" : name);
        item.Tag = section;
        item.IsChecked = _model.Section == section;
    }

    private void OnChosen(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is AppSection section)
        {
            _model.Section = section;
        }
    }
}

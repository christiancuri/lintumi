using Lintumi.Desktop.Rows;
using Lintumi.Desktop.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Lintumi.App.Controls;

/// <summary>The view for each kind of line.</summary>
public sealed partial class RowTemplates : DataTemplateSelector
{
    public DataTemplate? Conversation { get; set; }

    public DataTemplate? Code { get; set; }

    public DataTemplate? Person { get; set; }

    public DataTemplate? Day { get; set; }

    public DataTemplate? Bubble { get; set; }

    public DataTemplate? CodeCard { get; set; }

    protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container) => (item as Row)?.Content switch
    {
        ConversationRow => Conversation,
        CodeRow => Code,
        PersonRow => Person,
        DayRow => Day,
        BubbleRow => Bubble,
        CodeCardRow => CodeCard,
        _ => null,
    };
}

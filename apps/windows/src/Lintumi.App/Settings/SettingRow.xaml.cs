using Lintumi.App.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace Lintumi.App.Settings;

/// <summary>One line of a card: a name, a word about it, and a control that takes the name for screen readers.</summary>
[ContentProperty(Name = nameof(Control))]
public sealed partial class SettingRow : UserControl
{
    public SettingRow() => InitializeComponent();

    /// <summary>The first one has no line above it.</summary>
    public bool IsFirst
    {
        get => Line.Visibility == Visibility.Collapsed;
        set => Line.Visibility = Look.ShownIf(!value);
    }

    public UIElement? Control
    {
        get => Presenter.Content as UIElement;
        set => Presenter.Content = value;
    }

    internal void Show(string title, string? detail = null)
    {
        TitleText.Text = title;
        DetailText.Text = detail ?? "";
        DetailText.Visibility = Look.ShownIf(detail is not null);
        if (Presenter.Content is ToggleSwitch or Panel)
        {
            AutomationProperties.SetName((UIElement)Presenter.Content, title);
            AutomationProperties.SetHelpText((UIElement)Presenter.Content, detail ?? "");
        }
    }
}

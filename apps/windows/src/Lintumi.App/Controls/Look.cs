using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace Lintumi.App.Controls;

internal static class Look
{
    public static Visibility ShownIf(bool isShown) => isShown ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>A style of Themes/Styles.xaml. Its colors follow the theme by themselves.</summary>
    public static Style Style(string key) => (Style)Application.Current.Resources[key];

    /// <summary>A name for screen readers and a tooltip, for a control that shows only an icon.</summary>
    public static void Name(FrameworkElement element, string name)
    {
        AutomationProperties.SetName(element, name);
        ToolTipService.SetToolTip(element, name);
    }

    /// <summary>Screen readers say the new text of a live region.</summary>
    public static void Announce(FrameworkElement region) =>
        FrameworkElementAutomationPeer.CreatePeerForElement(region)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
}

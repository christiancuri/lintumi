using Lintumi.Core;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace Lintumi.App.Controls;

/// <summary>A small SIM in the color of its line. The name is always near it: the color alone says nothing.</summary>
public sealed partial class SimMark : PathIcon
{
    private const string Shape = "F0 M2,0 H7.5 L11,3.5 V12 A2,2 0 0 1 9,14 H2 A2,2 0 0 1 0,12 V2 A2,2 0 0 1 2,0 Z M3,6.5 V11.5 H8 V6.5 Z";

    public SimMark()
    {
        Data = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), Shape);
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
    }

    internal SimMark(SimColor color)
        : this() => Show(color);

    internal void Show(SimColor color) => Style = Look.Style(color + "Sim");

    /// <summary>On its own in a list. The line of the list says the name to screen readers.</summary>
    internal void Show(LineMark? line)
    {
        Visibility = Look.ShownIf(line is not null);
        if (line is not null)
        {
            Show(line.Color);
            ToolTipService.SetToolTip(this, App.Model.T.Format("SIM: {0}", line.Name));
        }
    }
}

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Lintumi.App.Controls;

/// <summary>One after the other, on as many lines as they need. The lines keep to the side the panel is on.</summary>
public sealed partial class WrapPanel : Panel
{
    public double Spacing { get; set; }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
        {
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        }

        return Place(availableSize.Width, arrange: false);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Place(finalSize.Width, arrange: true);
        return finalSize;
    }

    private Size Place(double width, bool arrange)
    {
        double x = 0, y = 0, line = 0, widest = 0;
        var row = new List<(UIElement Child, double X)>();
        void ArrangeRow()
        {
            var start = arrange && HorizontalAlignment == HorizontalAlignment.Right ? Math.Max(0, width - (x - Spacing)) : 0;
            foreach (var (child, left) in row.Where(_ => arrange))
            {
                child.Arrange(new Rect(new Point(start + left, y), child.DesiredSize));
            }

            row.Clear();
        }

        foreach (var child in Children)
        {
            if (child.Visibility == Visibility.Collapsed)
            {
                continue;
            }

            var size = child.DesiredSize;
            if (x > 0 && x + size.Width > width)
            {
                ArrangeRow();
                (x, y, line) = (0, y + line + Spacing, 0);
            }

            row.Add((child, x));
            widest = Math.Max(widest, x + size.Width);
            line = Math.Max(line, size.Height);
            x += size.Width + Spacing;
        }

        ArrangeRow();
        return new Size(widest, y + line);
    }
}

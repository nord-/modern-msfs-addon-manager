using System.Windows;
using System.Windows.Controls;

namespace AddonManager.App.Views;

/// <summary>
/// A card's pills: the last one is always at the bottom right, the ones before it go to the left and then up onto new lines. A
/// <c>WrapPanel</c> fills from the top left instead. Pills beyond <see cref="MaxLines"/> are not shown, so they never cover the card's text.
/// </summary>
public sealed class PillPanel : Panel
{
    public const int MaxLines = 3;

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (UIElement child in InternalChildren)
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));

        var lines = Lines(availableSize.Width).Take(MaxLines).ToList();
        return new Size(lines.Select(WidthOf).DefaultIfEmpty().Max(), lines.Sum(HeightOf));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var bottom = finalSize.Height;
        foreach (var (line, index) in Lines(finalSize.Width).Select((l, i) => (l, i)))
        {
            var right = finalSize.Width;
            var height = HeightOf(line);
            foreach (var child in line)
            {
                right -= child.DesiredSize.Width;
                child.Arrange(index < MaxLines ? new Rect(right, bottom - height, child.DesiredSize.Width, height) : default);
            }

            bottom -= height;
        }

        return finalSize;
    }

    private static double WidthOf(List<UIElement> line) => line.Sum(c => c.DesiredSize.Width);

    private static double HeightOf(List<UIElement> line) => line.Max(c => c.DesiredSize.Height);

    /// <summary>The lines from the bottom up, each from the right to the left.</summary>
    private List<List<UIElement>> Lines(double width)
    {
        var lines = new List<List<UIElement>>();
        foreach (var child in InternalChildren.Cast<UIElement>().Reverse())
        {
            // The rounding of a layout pass must not break a line that was measured to fit.
            if (lines.Count == 0 || WidthOf(lines[^1]) + child.DesiredSize.Width > width + 0.5)
                lines.Add([]);
            lines[^1].Add(child);
        }

        return lines;
    }
}

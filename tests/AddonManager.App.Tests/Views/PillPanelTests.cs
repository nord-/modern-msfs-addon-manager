using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using AddonManager.App.Views;

namespace AddonManager.App.Tests.Views;

public sealed class PillPanelTests
{
    /// <summary>Lays out pills of 40 x 10 in a panel 100 wide and returns where each is, as "x,y"; a hidden one is "-".</summary>
    private static string Layout(int pills)
    {
        var result = "";
        // WPF elements live only on an STA thread.
        var thread = new Thread(() =>
        {
            var panel = new PillPanel();
            for (var i = 0; i < pills; i++)
                panel.Children.Add(new Border { Width = 40, Height = 10 });
            panel.Measure(new Size(100, 500));
            panel.Arrange(new Rect(panel.DesiredSize));
            result = string.Join(" ", panel.Children.Cast<Border>().Select(LayoutInformation.GetLayoutSlot).Select(r => r.Width == 0 ? "-" : $"{r.X},{r.Y}"));
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return result;
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(2, "0,0 40,0")]
    [InlineData(3, "40,0 0,10 40,10")]
    [InlineData(7, "- 0,0 40,0 0,10 40,10 0,20 40,20")]
    public void The_last_pill_is_at_the_bottom_right_and_the_others_wrap_upwards(int pills, string expected)
        => Assert.Equal(expected, Layout(pills));
}

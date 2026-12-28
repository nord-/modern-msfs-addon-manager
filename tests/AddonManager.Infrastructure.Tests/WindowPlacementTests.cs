using System.Runtime.InteropServices;

namespace AddonManager.Infrastructure.Tests;

/// <summary>The window's saved place (#65).</summary>
public sealed class WindowPlacementTests : IDisposable
{
    private readonly TempFolder temp = new();

    private string FilePath => Path.Combine(temp.Root, "window.json");

    public void Dispose() => temp.Dispose();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint CreateWindowExW(int exStyle, string windowClass, string? name, int style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(nint window);

    [Fact]
    public void A_window_put_at_a_place_is_read_as_being_there()
    {
        // A hidden top-level window with a frame (WS_OVERLAPPEDWINDOW).
        var window = CreateWindowExW(0, "STATIC", null, 0x00CF0000, 0, 0, 100, 100, 0, 0, 0, 0);
        try
        {
            var placement = new WindowPlacement(120, 90, 720, 540, false);

            placement.Apply(window);

            Assert.Equal(placement, WindowPlacement.Of(window));
        }
        finally
        {
            DestroyWindow(window);
        }
    }

    [Fact]
    public void A_saved_place_is_read_back()
    {
        var placement = new WindowPlacement(-1900, 20, -500, 900, true);

        placement.Save(FilePath);

        Assert.Equal(placement, WindowPlacement.Load(FilePath));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("""{"Left":10,"Top":10,"Right":10,"Bottom":500}""")]
    public void A_file_that_cannot_be_used_gives_no_place(string? text)
    {
        if (text is not null)
            File.WriteAllText(FilePath, text);

        Assert.Null(WindowPlacement.Load(FilePath));
    }

    [Fact]
    public void A_place_that_cannot_be_saved_is_ignored()
        => new WindowPlacement(0, 0, 10, 10, false).Save(Path.Combine(temp.Root, "missing", "window.json"));

    [Theory]
    [InlineData(0, 0, 800, 600, true)]
    [InlineData(200_000, 200_000, 201_000, 201_000, false)]
    // Only the lower part, or only one corner, is on the primary screen: the title bar is out of reach.
    [InlineData(0, -100_000, 800, 200, false)]
    [InlineData(-100_000, 0, 1, 600, false)]
    public void A_place_is_on_screen_when_its_title_bar_is(int left, int top, int right, int bottom, bool onScreen)
        => Assert.Equal(onScreen, new WindowPlacement(left, top, right, bottom, false).IsOnScreen());
}

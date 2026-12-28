using AddonManager.App.Map;

namespace AddonManager.App.Tests.Map;

public sealed class MapAssetsTests
{
    [Theory]
    [InlineData("https://worldmap.example/index.html", "text/html; charset=utf-8")]
    [InlineData("https://worldmap.example/map.js", "text/javascript; charset=utf-8")]
    [InlineData("https://worldmap.example/lib/maplibre-gl.css", "text/css; charset=utf-8")]
    // MapLibre adds its version to the worker's address.
    [InlineData("https://worldmap.example/lib/maplibre-gl-worker.mjs?v=6.23.1", "text/javascript; charset=utf-8")]
    public void A_page_file_is_found(string url, string type)
    {
        var found = Assert.NotNull(MapAssets.Find(url));
        using var content = found.Content;
        Assert.Equal(type, found.ContentType);
        Assert.True(content.Length > 0);
    }

    [Theory]
    [InlineData("https://worldmap.example/")]
    [InlineData("https://worldmap.example/nope.js")]
    [InlineData("https://worldmap.example/lib/../../secret")]
    [InlineData("https://other.example/index.html")]
    [InlineData("not a url")]
    public void Anything_else_is_not(string url) => Assert.Null(MapAssets.Find(url));
}

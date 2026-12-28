using System.Reflection;

namespace AddonManager.App.Map;

/// <summary>The World Map page and MapLibre, answered from inside the exe under a made-up https address.</summary>
public static class MapAssets
{
    private const string Origin = "https://worldmap.example/";

    public const string PageUrl = Origin + "index.html";
    public const string Filter = Origin + "*";

    private static readonly Assembly Assembly = typeof(MapAssets).Assembly;

    // Resource names keep the folder separator MSBuild gave them, which is a backslash.
    private static readonly Dictionary<string, string> Resources = Assembly.GetManifestResourceNames()
        .Where(n => n.StartsWith("map/", StringComparison.Ordinal))
        .ToDictionary(n => n["map/".Length..].Replace('\\', '/'), StringComparer.Ordinal);

    /// <summary>The embedded file behind a request, or <c>null</c>.</summary>
    public static (Stream Content, string ContentType)? Find(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || !uri.GetLeftPart(UriPartial.Authority).Equals(Origin.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)
            || !Resources.TryGetValue(uri.AbsolutePath.TrimStart('/'), out var resource))
            return null;

        var type = Path.GetExtension(uri.AbsolutePath) switch
        {
            ".html" => "text/html",
            ".css" => "text/css",
            ".js" or ".mjs" => "text/javascript",
            _ => "text/plain",
        };
        return (Assembly.GetManifestResourceStream(resource)!, type + "; charset=utf-8");
    }
}

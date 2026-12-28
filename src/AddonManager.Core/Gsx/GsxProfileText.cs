namespace AddonManager.Core.Gsx;

/// <summary>Tells a GSX profile from any other <c>.ini</c> by its text (#49).</summary>
public static class GsxProfileText
{
    /// <summary>A profile has a <c>[general]</c> section and at least one parking key (<c>parkingsystem</c>, <c>parkingsystem_objectposition</c>, …).</summary>
    public static bool IsProfile(string text)
    {
        var lines = text.Split('\n').Select(l => l.Trim()).ToList();
        return lines.Contains("[general]", StringComparer.OrdinalIgnoreCase)
            && lines.Any(l => l.StartsWith("parkingsystem", StringComparison.OrdinalIgnoreCase) && l.Contains('='));
    }
}

namespace AddonManager.App.ViewModels;

/// <summary>The fixed copy of the wall's cards (plan 5a, D12).</summary>
public static class CardText
{
    /// <summary>The version as the card shows it: trimmed, with one leading "v"; <c>null</c> when blank.</summary>
    public static string? Version(string? version)
    {
        var trimmed = version?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return null;
        return trimmed[0] is 'v' or 'V' ? trimmed : "v" + trimmed;
    }

    /// <summary>The parts that are there, with " · " between them.</summary>
    public static string Join(params string?[] parts) => string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()));
}

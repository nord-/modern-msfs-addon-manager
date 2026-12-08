namespace AddonManager.App.ViewModels;

/// <summary>
/// A creator and a version for one line, kept apart so the view shows the creator plain and the version dimmed. <c>VersionPart</c> starts with
/// " · " when there is a creator in front of it.
/// </summary>
public sealed record CreditLine(string? Creator, string? VersionPart)
{
    /// <summary>The whole line as plain text, for a tooltip.</summary>
    public string Text => Creator + VersionPart;

    /// <summary>The credit of a creator and a version; a blank one counts as none, and <c>null</c> when both are missing.</summary>
    public static CreditLine? Of(string? creator, string? version)
    {
        var name = string.IsNullOrWhiteSpace(creator) ? null : creator.Trim();
        var v = CardText.Version(version);
        if (name is null && v is null)
            return null;
        return new CreditLine(name, v is not null && name is not null ? " · " + v : v);
    }
}

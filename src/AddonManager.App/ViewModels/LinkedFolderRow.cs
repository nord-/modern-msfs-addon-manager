using AddonManager.Core.Community;

namespace AddonManager.App.ViewModels;

/// <summary>One row of "Linked from other folders", on the first-run screen and in Settings.</summary>
public sealed record LinkedFolderRow(string Folder, string Text)
{
    // What a screen reader says for the row.
    public override string ToString() => Text;

    public static IReadOnlyList<LinkedFolderRow> From(IReadOnlyList<LinkedFolder> folders)
        => [.. folders.Select(f => new LinkedFolderRow(f.Folder, $"{f.Folder} · {f.Count} add-on{(f.Count == 1 ? "" : "s")}"))];
}

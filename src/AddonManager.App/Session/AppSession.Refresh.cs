using AddonManager.Core.Cards;
using AddonManager.Core.Packages;

namespace AddonManager.App.Session;

public sealed partial class AppSession
{
    public Task RefreshCardAsync(CardRef card, bool full) => Task.Run(() =>
    {
        Card? Shown() => Current.Board is { } board ? card.In(board) : null;
        return Shown() is null
            ? Task.CompletedTask
            // Asked again when the list is made, since a run before this one may have changed the card.
            : ScanAsync(_ => Shown() is { } now ? [.. CopiesOn(now).Select(c => c.Path)] : [], full);
    });

    /// <summary>The copies of the card's folder Packages; a Not found one is looked for where it was last seen.</summary>
    private static IEnumerable<PackageCopy> CopiesOn(Card card)
        => card.Packages.Where(p => p.Kind == PackageKind.Folder).SelectMany(p => p switch
        {
            { Copies.Count: > 0 } => p.Copies,
            { Library: { } library } => [new PackageCopy(p.Name, p.Path, library, Manifest.Empty)],
            _ => [],
        });
}

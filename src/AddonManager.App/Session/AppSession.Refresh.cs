using AddonManager.Core.Cards;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using AddonManager.Infrastructure;

namespace AddonManager.App.Session;

public sealed partial class AppSession
{
    public Task<string?> RefreshCardAsync(CardRef card, bool full) => Task.Run(() =>
    {
        while (true)
        {
            ScanService scans;
            BoardInput known;
            Card found;
            bool showGsx;
            lock (gate)
            {
                if (disposed || !IsReady || services?.Scans is not { } current || latestInput is null || view.Board is not { } board || card.In(board) is not { } shown)
                    return null;
                (scans, known, found, showGsx) = (current, latestInput, shown, State.ShowGsx);
            }

            // Read outside the lock: a slow disk must not hold up the wall.
            PackageReread reread;
            GsxFolderContent gsx;
            try
            {
                reread = scans.Reread(CopiesOn(found), known.Contents, full);
                gsx = scans.ReadGsx(showGsx);
            }
            catch (Exception e)
            {
                // After Dispose a cancelled read or a disposed database is expected.
                return disposed ? null : e is UserDataException ? e.Message : $"The card could not be refreshed: {e.Message}";
            }

            var superseded = false;
            var message = Resettle((_, input) => input.WithReread(reread).WithGsx(gsx), save: false, wanted: input =>
            {
                // A scan, a switch or another refresh came in while this one read: read again rather than overwrite it with older facts.
                superseded = !ReferenceEquals(input, known);
                // A refresh on opening that found nothing new leaves the board, and with it the open dialog, alone.
                return !superseded && (full || reread.Content.Read > 0 || reread.Content.FailedCount > 0
                    || gsx.Found != input.GsxFolderFound || !gsx.Profiles.SequenceEqual(input.Profiles)
                    || reread.Looked.Any(c => reread.Found.Any(f => f.Path == c.Path) != input.Index.FindByPath(c.Path) is not null));
            });
            if (!superseded)
                return message;
        }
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

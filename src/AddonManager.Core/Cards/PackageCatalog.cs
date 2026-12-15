using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;

namespace AddonManager.Core.Cards;

/// <summary>Gathers everything known about each Package into a <see cref="PackageSummary"/> (spec 6.1 to 6.4, rules A1 and A6).</summary>
public static class PackageCatalog
{
    /// <summary>The Package under a name, from the index and what was last seen; a pure function of its arguments.</summary>
    public static IReadOnlyDictionary<PackageName, PackageSummary> Build(UserState state, BoardInput input)
    {
        var context = new Context(state, input);
        var result = new Dictionary<PackageName, PackageSummary>();
        foreach (var name in context.Names().OrderBy(n => n.Value, StringComparer.OrdinalIgnoreCase))
        {
            var summary = context.Summarise(name);
            if (summary is not null)
            {
                result[name] = summary;
            }
        }

        return result;
    }

    /// <summary>
    /// Stores a memo for every Found Package with content that was read completely (rule R3: not Failed).
    /// Returns true when any memo was added or differs; the caller saves.
    /// </summary>
    public static bool Remember(UserState state, IReadOnlyDictionary<PackageName, PackageSummary> packages, BoardInput input)
    {
        var changed = false;
        foreach (var (name, s) in packages)
        {
            if (s.Presence != Presence.Found || !s.HasContent || !input.IsSettled(s.Path))
            {
                continue;
            }

            var memo = new PackageMemo(s.Path, s.Source, s.DisplayName, s.ContentType, s.Version, s.ThumbnailPath, [.. s.OwnCodes], [.. s.Containers], s.Role, [.. s.Airports])
            {
                TypeDesignators = [.. s.TypeDesignators],
            };
            var current = state.Packages.GetValueOrDefault(name);
            if (current is null || !memo.SameAs(current.Memo))
            {
                state.Packages[name] = (current ?? new PackageState()) with { Memo = memo };
                changed = true;
            }
        }

        return changed;
    }

    private sealed class Context
    {
        private readonly UserState state;
        private readonly BoardInput input;
        private readonly Dictionary<string, PackageContent> contentByPath = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<PackageName> simManaged = [];
        private readonly Dictionary<string, List<AirportCode>> codesByPath = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<AirportCode>> ownCodesByPath = new(StringComparer.OrdinalIgnoreCase);

        public Context(UserState state, BoardInput input)
        {
            this.state = state;
            this.input = input;
            foreach (var content in input.Contents)
            {
                contentByPath.TryAdd(PathNormalizer.Normalize(content.Path), content);
                if (content.Source == PackageSource.SimManaged)
                {
                    simManaged.Add(content.Name);
                }
            }

            foreach (var group in AirportCatalog.RealLinks(input.Analysis.AirportLinks).SelectMany(g => g)
                         .GroupBy(l => PathNormalizer.Normalize(l.Package.Path), StringComparer.OrdinalIgnoreCase))
            {
                codesByPath[group.Key] = [.. group.Select(l => l.Code).Distinct().OrderBy(c => c.Value, StringComparer.Ordinal)];
            }

            foreach (var group in input.OwnLinks.GroupBy(l => PathNormalizer.Normalize(l.Package.Path), StringComparer.OrdinalIgnoreCase))
            {
                ownCodesByPath[group.Key] = [.. group.Select(l => l.Code).Distinct().OrderBy(c => c.Value, StringComparer.Ordinal)];
            }
        }

        public IEnumerable<PackageName> Names()
        {
            var names = new HashSet<PackageName>(input.Index.Names);
            // A carded Package keeps its row even when a Sim-managed package shares its name (it is Not found on its card, spec 6.1).
            names.UnionWith(state.Packages.Where(p => p.Value.Memo is not null && (p.Value.CardId is not null || !simManaged.Contains(p.Key))).Select(p => p.Key));
            return names;
        }

        public PackageSummary? Summarise(PackageName name)
        {
            var memo = state.Packages.GetValueOrDefault(name)?.Memo;
            var copyPaths = input.Index.CopiesOf(name).Select(c => c.Path).Order(StringComparer.OrdinalIgnoreCase).ToList();

            // The copy Community links to, else the first in Library order; Community is read at every scan and always wins (spec 5).
            var copy = PackageFacts.ActiveCopy(name, input.Index, input.Community);
            if (copy is not null)
            {
                return Make(name, copy.Path, PackageSource.Library, Presence.Found, LockReason.None, Content(copy.Path), copy, memo, copyPaths);
            }

            // A Package that is on no card and has no copy has vanished; it gets no summary so Settlement forgets it.
            if (memo is null || state.CardOf(PackageKey.Folder(name)) is null)
            {
                return null;
            }

            // A carded Package no copy of which is indexed is Not found, whatever the reason: a deleted folder, a Library whose drive is not connected,
            // or a folder discovery could not read (spec 3.1, 4.4; rule 6).
            if (LibraryRoots.Innermost(state.Libraries, memo.Path) is not null)
            {
                return Make(name, memo.Path, memo.Source, Presence.NotFound, LockReason.None, null, null, memo, copyPaths);
            }

            // No registered Library holds it: it is still there (off and locked) when the folder exists, or when the input has no list of present folders
            // (a test input; every board from a completed run has one); else it is gone, since the app can't tell an unplugged drive outside the Libraries from a deleted folder (spec 6.1).
            var present = input.PresentOutsideLibraries is not { } outside || outside.Contains(PathNormalizer.Normalize(memo.Path));
            return present
                ? Make(name, memo.Path, memo.Source, Presence.Found, LockReason.NotInRegisteredLibrary, Content(memo.Path), null, memo, copyPaths)
                : Make(name, memo.Path, memo.Source, Presence.NotFound, LockReason.None, null, null, memo, copyPaths);
        }

        private PackageContent? Content(string? path) => path is null ? null : contentByPath.GetValueOrDefault(PathNormalizer.Normalize(path));

        private PackageSummary Make(
            PackageName name,
            string path,
            PackageSource source,
            Presence presence,
            LockReason lockReason,
            PackageContent? content,
            PackageCopy? copy,
            PackageMemo? memo,
            IReadOnlyList<string> copyPaths)
        {
            // A deleted scan cache must only cost a rescan (spec 11): a Package on a card, or one that can't be seen, keeps its memo facts.
            var remembered = content is null && memo is not null && (presence != Presence.Found || state.CardOf(PackageKey.Folder(name)) is not null) ? memo : null;
            var manifest = content?.Manifest ?? copy?.Manifest;
            var title = manifest?.Title;
            var onLibrary = source == PackageSource.Library;

            // The section follows the content type at every read; nothing about it is stored (spec 3.2). A Not found Package uses the remembered content type.
            var section = CategoryRules.Final(manifest?.ContentType ?? remembered?.ContentType);

            // Every copy's Libraries decide eligibility; with no indexed copy, the memo's Libraries do.
            IEnumerable<string> libraryPaths = copyPaths.Count > 0 ? copyPaths : [memo?.Path ?? path];
            IReadOnlyList<Category> librarySections = onLibrary
                ? [.. libraryPaths.SelectMany(p => LibraryRoots.SectionsOf(state.Libraries, p)).Distinct().Order()]
                : [];

            // What the card makes of the remembered ICAO codes is what it makes of a found Package's own: its manual codes are added, its removed ones dropped.
            IReadOnlyList<AirportCode> ownCodes = content is not null ? ownCodesByPath.GetValueOrDefault(PathNormalizer.Normalize(content.Path)) ?? [] : remembered?.Codes ?? [];
            IReadOnlyList<AirportCode> codes = content is not null
                ? codesByPath.GetValueOrDefault(PathNormalizer.Normalize(content.Path)) ?? []
                : remembered is null ? [] : CardAdjusted(name, ownCodes);

            return new PackageSummary(
                name,
                !string.IsNullOrWhiteSpace(title) ? title : remembered?.DisplayName ?? name.Value,
                path,
                source,
                presence,
                lockReason,
                content is not null,
                section,
                manifest?.ContentType ?? remembered?.ContentType,
                manifest?.PackageVersion ?? remembered?.Version,
                content is not null ? content.ThumbnailPath : remembered?.ThumbnailPath,
                codes,
                ownCodes,
                content is not null ? input.Analysis.Aircraft.ContainersOf(content) : remembered?.Containers ?? [],
                content is not null ? input.Analysis.Aircraft.RoleOf(content) : remembered?.Role ?? AircraftRole.None,
                onLibrary ? LibraryRoots.Innermost(state.Libraries, path) : null,
                librarySections,
                copyPaths,
                content is not null ? RecordsOf([.. codes.Union(ownCodes).OrderBy(c => c.Value, StringComparer.Ordinal)]) : remembered?.Airports ?? [],
                content is not null ? DesignatorsOf(content) : remembered?.TypeDesignators ?? [])
            {
                Creator = manifest?.Creator,
            };
        }

        /// <summary>The Package's own ICAO codes as its Scenery card shows them: removed ones gone, manual ones added (as <see cref="CardLinks.Overrides"/> does for a found Package).</summary>
        private IReadOnlyList<AirportCode> CardAdjusted(PackageName name, IReadOnlyList<AirportCode> own)
        {
            var card = state.CardOf(PackageKey.Folder(name));
            return card is null || card.Section != Category.Scenery
                ? own
                : [.. own.Where(c => !card.RemovedCodes.Contains(c)).Concat(card.Codes).Distinct().OrderBy(c => c.Value, StringComparer.Ordinal)];
        }

        private IReadOnlyList<AirportRecord> RecordsOf(IEnumerable<AirportCode> codes)
            => [.. codes.Where(c => input.Analysis.Airports.TryGetValue(c, out var a) && (!string.IsNullOrWhiteSpace(a.Name) || a.Position is not null))
                .Select(c => new AirportRecord(c, input.Analysis.Airports[c].Name, input.Analysis.Airports[c].Position))];

        private static IReadOnlyList<string> DesignatorsOf(PackageContent content)
            => [.. content.AircraftConfigs.Select(a => a.TypeDesignator).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];
    }
}

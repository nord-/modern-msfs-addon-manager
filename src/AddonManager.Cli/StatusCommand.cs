using AddonManager.Core.Community;
using AddonManager.Core.Packages;
using AddonManager.Infrastructure;
using AddonManager.Sim2020;

namespace AddonManager.Cli;

/// <summary>Shows what the engine sees on this machine. Never creates, removes or saves anything.</summary>
internal static class StatusCommand
{
    public const string Usage = "Usage: AddonManager.Cli status [--library <path>]";

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (!LibraryOptions.TryParse(args, out var libraryArgs, out var rest, out var libraryError))
        {
            error.WriteLine(libraryError);
            return 2;
        }

        if (rest.Length > 0)
        {
            error.WriteLine(Usage);
            return 2;
        }

        // A missing file means first run: status never creates it.
        Core.State.UserState state;
        try
        {
            // Opening an existing file CacheOnly may touch only the cache tables and side files, never the user tables.
            if (File.Exists(AppPaths.DatabaseFile))
            {
                using var db = UserDataDatabase.Open(AppPaths.DatabaseFile, UserDataAccess.CacheOnly);
                state = new SqliteUserStateStore(db).Load();
            }
            else
            {
                state = new Core.State.UserState();
            }
        }
        catch (UserDataException ex)
        {
            output.WriteLine($"User data cannot be used and was left untouched: {ex.Message}");
            return 1;
        }

        // The stored Packages root is part of the user state, so the install is located after loading it.
        var paths = InstallPaths.Resolve(state, output);
        if (paths is null)
            return 1;

        output.WriteLine($"UserCfg.opt:  {paths.UserCfgPath ?? "(Packages root picked by the user)"}");
        output.WriteLine($"Packages:     {paths.PackagesPath}");
        output.WriteLine($"Community:    {paths.CommunityPath}");
        output.WriteLine($"Official:     {paths.OfficialPath ?? "(not found)"}");
        output.WriteLine($"User data:    {AppPaths.DatabaseFile}");
        output.WriteLine();

        var entries = new CommunityReader(paths.CommunityPath).Read();

        // --library replaces the stored Libraries for this run; nothing is saved.
        IReadOnlyList<LibraryRoot> libraries = libraryArgs.Count > 0 ? libraryArgs : state.Libraries;
        if (libraries.Count == 0)
        {
            output.WriteLine(LibraryOptions.NoneRegistered);
        }
        else
        {
            output.WriteLine("Libraries:");
            foreach (var library in libraries)
                output.WriteLine($"  {library.Path}");
        }
        output.WriteLine();

        var discovery = LibraryScanner.Discover(libraries, paths.OfficialPath is null ? [paths.CommunityPath] : [paths.CommunityPath, paths.OfficialPath]);
        var index = new PackageIndex(discovery.Packages, discovery.Libraries, discovery.Unreachable);
        var classified = CommunityClassifier.Classify(entries, index);

        output.WriteLine($"Packages in Libraries: {discovery.Packages.Count}");
        output.WriteLine($"Community entries: {entries.Count}");
        foreach (var group in classified.GroupBy(e => e.Case).OrderBy(g => g.Key))
            output.WriteLine($"  {group.Key,-9} {group.Count()}");
        output.WriteLine();

        var duplicates = index.Names.Where(index.IsDuplicateCopy).OrderBy(n => n.Value, StringComparer.OrdinalIgnoreCase).ToList();
        output.WriteLine($"Duplicate copies: {duplicates.Count}");
        foreach (var name in duplicates)
        {
            var communityTarget = CommunityLinks.LinksTo(classified, name).FirstOrDefault()?.Entry.Target;
            var active = ActiveCopySelector.Select(name, index, communityTarget, chosenPath: null);
            output.WriteLine($"  {name}");
            foreach (var copy in index.CopiesOf(name))
                output.WriteLine($"    {(copy == active ? "*" : " ")} {copy.Path}");
        }
        output.WriteLine();

        output.WriteLine($"Unreachable Libraries: {discovery.Unreachable.Count}");
        foreach (var library in discovery.Unreachable)
            output.WriteLine($"  {library.Path}");

        foreach (var e in classified.Where(e => e.Case == EntryCase.Broken))
            output.WriteLine($"Broken: {e.Entry.Name}{(e.Entry.Target is null ? "" : " -> " + e.Entry.Target)}");

        return 0;
    }
}

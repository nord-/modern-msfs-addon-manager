using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Infrastructure;
using AddonManager.Sim2020;

namespace AddonManager.App.Tests.Session;

/// <summary>
/// A temp "sim machine": a Packages root with Community and Official\Steam, Libraries, a GSX folder and a database file.
/// Junctions are made with <see cref="JunctionFileSystem"/>, which only tests may use.
/// </summary>
public sealed class SimMachine : IDisposable
{
    private readonly TempFolder temp = new();
    private readonly JunctionFileSystem links = new();

    public SimMachine()
    {
        PackagesRoot = Directory.CreateDirectory(Path.Combine(temp.Root, "Packages")).FullName;
        Community = Directory.CreateDirectory(Path.Combine(PackagesRoot, "Community")).FullName;
        Directory.CreateDirectory(Path.Combine(PackagesRoot, "Official", "Steam"));
        Gsx = Directory.CreateDirectory(Path.Combine(temp.Root, "Gsx")).FullName;
        Directory.CreateDirectory(Path.Combine(temp.Root, "data"));
        DatabaseFile = Path.Combine(temp.Root, "data", "userdata.db");
        Paths = InstallLocator.FromPackagesRoot(PackagesRoot)!;
    }

    public string Root => temp.Root;

    public string PackagesRoot { get; }

    public string Community { get; }

    public string Gsx { get; }

    public string DatabaseFile { get; }

    public SimPaths Paths { get; }

    /// <summary>Creates a Library folder (empty) and returns its path.</summary>
    public string AddLibrary(string name = "Lib")
    {
        var path = Directory.CreateDirectory(Path.Combine(temp.Root, name)).FullName;
        return path;
    }

    /// <summary>Creates a Package folder with a manifest in a Library and returns its path.</summary>
    public string AddPackage(string name, string library = "Lib", string contentType = "SCENERY")
    {
        var path = Directory.CreateDirectory(Path.Combine(temp.Root, library, name)).FullName;
        var manifest = Path.Combine(path, "manifest.json");
        File.WriteAllText(manifest, $$"""{"title":"{{name}}","content_type":"{{contentType}}","package_version":"1.0.0"}""");
        return path;
    }

    /// <summary>Creates an aircraft that comes with the sim, with one Container.</summary>
    public void AddBuiltInAircraft(string name, string container)
    {
        var path = Path.Combine(PackagesRoot, "Official", "Steam", name);
        var folder = Directory.CreateDirectory(Path.Combine(path, "SimObjects", "Airplanes", container)).FullName;
        File.WriteAllText(Path.Combine(folder, "aircraft.cfg"), "[GENERAL]");
        File.WriteAllText(Path.Combine(path, "manifest.json"), $$"""{"title":"{{name}}","content_type":"AIRCRAFT","package_version":"1.0.0"}""");
        File.WriteAllText(Path.Combine(path, "layout.json"), $$"""{"content":[{"path":"SimObjects/Airplanes/{{container}}/aircraft.cfg","size":9,"date":0}]}""");
    }

    /// <summary>Links a Package of a Library in Community, under its own name or under <paramref name="linkName"/> (as another tool would).</summary>
    public void Link(string name, string library = "Lib", string? linkName = null)
    {
        links.CreateJunction(Path.Combine(Community, linkName ?? name), Path.Combine(temp.Root, library, name));
    }

    public void Unlink(string name)
    {
        links.RemoveLink(Path.Combine(Community, name));
    }

    /// <summary>Moves a Package folder to another Library, so a link to its old place is left Broken.</summary>
    public void MovePackage(string name, string fromLibrary, string toLibrary)
    {
        var target = Path.Combine(temp.Root, toLibrary, name);
        Directory.Move(Path.Combine(temp.Root, fromLibrary, name), target);
    }

    public void WriteGsx(string fileName)
    {
        var file = Path.Combine(Gsx, fileName);
        File.WriteAllText(file, "[x]");
    }

    /// <summary>Stores a state with one Library in the database, as if a first run had been completed earlier.</summary>
    public void SeedLibrary(string library)
    {
        using var database = UserDataDatabase.Open(DatabaseFile, UserDataAccess.Full);
        var store = new SqliteUserStateStore(database);
        var state = store.Load();
        state.Libraries.Add(new LibraryRoot(library));
        store.Save(state);
    }

    public IReadOnlyList<string> ListCommunity()
        => [.. Directory.EnumerateFileSystemEntries(Community)
            .Select(p => $"{System.IO.Path.GetFileName(p)} -> {JunctionFileSystem.ReadLinkTarget(p)}")
            .Order()];

    public IReadOnlyList<string> ListGsx()
        => [.. new DirectoryInfo(Gsx).EnumerateFileSystemInfos()
            .Select(i => $"{i.Name}|{(i as FileInfo)?.Length}|{i.LastWriteTimeUtc.Ticks}")
            .Order()];

    public void Dispose() => temp.Dispose();
}

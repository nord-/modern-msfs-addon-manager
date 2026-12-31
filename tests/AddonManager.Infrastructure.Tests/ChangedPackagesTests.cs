using AddonManager.Core.Packages;

namespace AddonManager.Infrastructure.Tests;

public sealed class ChangedPackagesTests : IDisposable
{
    private readonly TempFolder temp = new();
    private readonly string lib;
    private readonly string p1;
    private readonly PackageIndex index;

    public ChangedPackagesTests()
    {
        lib = Path.Combine(temp.Root, "lib");
        p1 = temp.MakePackage(@"lib\sub\p1");
        var library = new LibraryRoot(lib);
        index = new PackageIndex([new PackageCopy(new PackageName("p1"), p1, library, Manifest.Empty)], [library], [], []);
    }

    public void Dispose() => temp.Dispose();

    /// <summary>Null when everything has to be scanned.</summary>
    private IReadOnlyList<string>? Folders(params string[] paths)
        => ChangedPackages.FoldersOf(paths, index) is { Everything: false } changed ? changed.Folders : null;

    [Fact]
    public void A_file_in_a_package_gives_the_package() => Assert.Equal([p1], Folders(Path.Combine(p1, "scenery", "a.bgl")));

    [Fact]
    public void A_deleted_package_gives_itself()
    {
        Directory.Delete(p1, true);

        Assert.Equal([p1], Folders(p1));
    }

    [Fact]
    public void A_new_package_is_given_once_for_many_files()
    {
        var p2 = temp.MakePackage(@"lib\p2");

        Assert.Equal([p2], Folders(p2, Path.Combine(p2, "manifest.json"), Path.Combine(p2, "layout.json")));
    }

    [Fact]
    public void A_renamed_package_gives_both_names()
    {
        var p2 = Path.Combine(lib, "sub", "p2");
        Directory.Move(p1, p2);

        Assert.Equal([p1, p2], Folders(p1, p2));
    }

    [Fact]
    public void A_new_folder_that_holds_packages_asks_for_everything()
    {
        temp.MakePackage(@"lib\many\p2");

        Assert.Null(Folders(Path.Combine(lib, "many")));
    }

    [Fact]
    public void A_deleted_folder_that_held_known_packages_asks_for_everything()
    {
        Directory.Delete(Path.Combine(lib, "sub"), true);

        Assert.Null(Folders(Path.Combine(lib, "sub")));
        Assert.Equal([p1], ChangedPackages.FoldersOf([Path.Combine(lib, "sub")], index).Folders);
    }

    [Fact]
    public void A_manifest_deeper_down_in_a_new_package_is_no_package_of_its_own()
    {
        var p2 = temp.MakePackage(@"lib\p2");
        var web = temp.MakePackage(@"lib\p2\html_ui\app");

        Assert.Equal([p2], Folders(web, Path.Combine(web, "manifest.json")));
    }

    [Fact]
    public void A_package_in_a_hidden_folder_is_ignored_as_a_scan_ignores_it()
    {
        var binned = temp.MakePackage(@"lib\bin\p2");
        File.SetAttributes(Path.Combine(lib, "bin"), FileAttributes.Directory | FileAttributes.Hidden);

        Assert.Empty(Folders(binned)!);
    }

    [Fact]
    public void A_package_replaced_by_one_inside_it_gives_both()
    {
        File.Delete(Path.Combine(p1, "manifest.json"));
        var inner = temp.MakePackage(@"lib\sub\p1\inner");

        Assert.Equal([p1, inner], Folders(inner));
    }

    [Fact]
    public void A_known_folder_that_is_no_package_any_more_asks_for_everything()
    {
        File.Delete(Path.Combine(p1, "manifest.json"));
        temp.MakePackage(@"lib\sub\p1\inner");

        Assert.Null(Folders(p1));
    }

    [Fact]
    public void A_file_outside_every_package_and_an_unknown_path_that_is_gone_are_ignored()
    {
        var readme = Path.Combine(lib, "readme.txt");
        File.WriteAllText(readme, "x");

        Assert.Empty(Folders(readme, Path.Combine(lib, "gone"), Path.Combine(temp.Root, "elsewhere", "x"))!);
    }
}

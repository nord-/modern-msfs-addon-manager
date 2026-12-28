using System.IO.Compression;
using System.Text;

namespace AddonManager.Infrastructure.Tests;

public sealed class GsxImporterTests : IDisposable
{
    private const string Profile = "[general]\r\ncreator = LVFR\r\n\r\n[gate 1]\r\nparkingsystem = Marshaller\r\n";
    private const string Settings = "[general]\r\ncolor = red\r\n";

    private readonly TempFolder temp = new();

    public void Dispose() => temp.Dispose();

    private string Loose(string name, string text = "")
    {
        var path = Path.Combine(temp.Root, name);
        File.WriteAllText(path, text);
        return path;
    }

    private string Zip(params (string Entry, string Text)[] entries)
    {
        var path = Path.Combine(temp.Root, "drop.zip");
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (entry, text) in entries)
        {
            using var writer = new StreamWriter(archive.CreateEntry(entry).Open());
            writer.Write(text);
        }

        return path;
    }

    private static string[] Names(GsxDrop drop) => [.. drop.Files.Select(f => f.Name)];

    [Fact]
    public void A_zip_gives_its_profile_and_the_scripts_beside_it()
    {
        var drop = GsxImporter.Read([Zip(("lemd-LVFR.ini", Profile), ("lemd-LVFR.py", "a"), ("lemd-LVFR_handler.py", "b"), ("readme.txt", "c"))]);

        Assert.Equal(["lemd-LVFR.ini", "lemd-LVFR.py", "lemd-LVFR_handler.py"], Names(drop));
        Assert.Null(drop.Message);
        Assert.Equal(Profile, Encoding.UTF8.GetString(drop.Files[0].Content));
    }

    [Fact]
    public void Only_the_folder_of_the_profile_counts_in_a_scenery_zip()
    {
        var drop = GsxImporter.Read([Zip(("scenery/config.ini", Settings), ("scenery/tool.py", "x"), ("GSX/essa-x.ini", Profile), ("GSX/essa-x.py", "y"))]);

        Assert.Equal(["essa-x.ini", "essa-x.py"], Names(drop));
    }

    [Fact]
    public void Several_loose_files_are_taken_together_and_the_rest_is_named()
    {
        var drop = GsxImporter.Read([Loose("essa-x.py"), Loose("essa-x.ini", Profile), Loose("other.ini", Settings), Loose("readme.txt")]);

        Assert.Equal(["essa-x.ini", "essa-x.py"], Names(drop));
        Assert.Equal("Not part of a GSX profile, so not added: other.ini, readme.txt.", drop.Message);
    }

    [Fact]
    public void A_drop_without_a_profile_is_refused()
    {
        var folder = Directory.CreateDirectory(Path.Combine(temp.Root, "add-on")).FullName;

        foreach (var drop in new[] { GsxImporter.Read([Loose("essa.ini", Settings), Loose("essa.py")]), GsxImporter.Read([folder]), GsxImporter.Read([Zip(("a/b.bgl", "x"))]) })
            Assert.Equal((0, GsxImporter.NotGsxText), (drop.Files.Count, drop.Message));
    }

    [Theory]
    [InlineData("arlanda.ini", "arlanda.ini", "ICAO code")]
    [InlineData("a/essa-x.ini", "b/essa-x.ini", "more than one essa-x.ini")]
    public void A_name_that_cannot_be_used_refuses_the_whole_drop(string first, string second, string reason)
    {
        var drop = GsxImporter.Read([first == second ? Zip((first, Profile), ("essa-ok.ini", Profile)) : Zip((first, Profile), (second, Profile))]);

        Assert.Empty(drop.Files);
        Assert.Contains(reason, drop.Message);
    }

    [Theory]
    [InlineData("../essa-x.ini")]
    [InlineData("..\\essa-x.ini")]
    [InlineData("essa-x:stream.ini")]
    public void A_zip_entry_never_names_a_place_outside_the_folder(string entry)
    {
        var drop = GsxImporter.Read([Zip((entry, Profile))]);

        Assert.All(drop.Files, f => Assert.Equal("essa-x.ini", f.Name));
    }

    [Fact]
    public void A_damaged_zip_is_a_message() => Assert.StartsWith("The file can't be read: ", GsxImporter.Read([Loose("x.zip", "not a zip")]).Message);

    [Fact]
    public void Writing_replaces_a_file_of_the_same_name_and_leaves_nothing_else()
    {
        var folder = Directory.CreateDirectory(Path.Combine(temp.Root, "gsx")).FullName;
        File.WriteAllText(Path.Combine(folder, "ESSA-x.ini"), "old and longer than the new one");

        GsxImporter.Write(folder, [new GsxFile("essa-x.ini", "new"u8.ToArray())]);

        Assert.Equal("new", File.ReadAllText(Assert.Single(Directory.GetFiles(folder))));
    }

    [Fact]
    public void A_turned_off_file_that_cannot_be_deleted_still_leaves_the_new_profile_whole()
    {
        var folder = Directory.CreateDirectory(Path.Combine(temp.Root, "gsx")).FullName;
        var off = Path.Combine(folder, "essa-x.off");
        File.WriteAllText(off, "old");
        File.SetAttributes(off, FileAttributes.ReadOnly);

        Assert.Throws<UnauthorizedAccessException>(
            () => GsxImporter.Write(folder, [new GsxFile("essa-x.ini", "new"u8.ToArray()), new GsxFile("essa-x.py", "new"u8.ToArray())]));

        File.SetAttributes(off, FileAttributes.Normal);
        Assert.Equal("new", File.ReadAllText(Path.Combine(folder, "essa-x.py")));
    }

    [Fact]
    public void A_dropped_script_that_is_gone_refuses_the_whole_drop()
    {
        var drop = GsxImporter.Read([Loose("essa-x.ini", Profile), Path.Combine(temp.Root, "essa-x.py")]);

        Assert.Empty(drop.Files);
        Assert.StartsWith("The file can't be read: ", drop.Message);
    }

    [Fact]
    public void A_drop_that_unpacks_to_too_many_files_is_refused()
    {
        var scripts = Enumerable.Range(0, 200).Select(i => ($"essa-{i}.py", "x"));

        var drop = GsxImporter.Read([Zip([("essa-x.ini", Profile), .. scripts])]);

        Assert.Empty(drop.Files);
        Assert.Contains("too many files", drop.Message);
    }

    [Fact]
    public void Writing_leaves_a_tmp_file_that_was_already_there()
    {
        var folder = Directory.CreateDirectory(Path.Combine(temp.Root, "gsx")).FullName;
        var other = Path.Combine(folder, "essa-x.ini.tmp");
        File.WriteAllText(other, "mine");

        GsxImporter.Write(folder, [new GsxFile("essa-x.ini", "new"u8.ToArray())]);

        Assert.Equal("mine", File.ReadAllText(other));
    }
}

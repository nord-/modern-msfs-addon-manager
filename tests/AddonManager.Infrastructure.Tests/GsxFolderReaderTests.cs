using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using AddonManager.Core.Packages;
using AddonManager.Core.State;

namespace AddonManager.Infrastructure.Tests;

public sealed class GsxFolderReaderTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Reads_the_files_of_the_folder()
    {
        File.WriteAllText(Path.Combine(_temp.Root, "LPMA.ini"), "");

        var content = GsxFolderReader.Read(_temp.Root);

        Assert.True(content.Found);
        Assert.Equal(Path.Combine(_temp.Root, "LPMA.ini"), Assert.Single(content.Profiles).Path);
    }

    [Fact]
    public void Only_ini_files_are_profiles()
    {
        foreach (var name in new[] { "essa-x.ini", "essa-y.off", "essa.py", "readme.txt" })
            File.WriteAllText(Path.Combine(_temp.Root, name), "");

        var content = GsxFolderReader.Read(_temp.Root);
        var input = BoardInput.WithoutContent(new PackageIndex([], []), []).WithGsx(content);
        var profiles = ProfileCatalog.Build(new UserState(), input);

        Assert.Equal(Path.Combine(_temp.Root, "essa-x.ini"), Assert.Single(content.Profiles).Path);
        AirportCode.TryParse("ESSA", out var essa);
        Assert.Equal(GsxMark.Installed, GsxStatus.For(essa, profiles).Status);
    }

    [Fact]
    public void A_missing_folder_is_not_found()
    {
        var content = GsxFolderReader.Read(Path.Combine(_temp.Root, "nope"));

        Assert.False(content.Found);
        Assert.Empty(content.Profiles);
    }

    [Fact]
    public void A_folder_that_cannot_be_listed_is_not_found()
    {
        Assert.False(GsxFolderReader.Read(_temp.Root, _ => throw new UnauthorizedAccessException()).Found);
        Assert.False(GsxFolderReader.Read(_temp.Root, _ => throw new IOException()).Found);
    }

    [Fact]
    public void Subfolders_are_not_read()
    {
        Directory.CreateDirectory(Path.Combine(_temp.Root, "sub"));
        File.WriteAllText(Path.Combine(_temp.Root, "sub", "eham.ini"), "");

        var content = GsxFolderReader.Read(_temp.Root);

        Assert.True(content.Found);
        Assert.Empty(content.Profiles);
    }

    private Core.Cards.GsxProfile ReadProfile(string fileName, string text)
    {
        File.WriteAllText(Path.Combine(_temp.Root, fileName), text);
        return Assert.Single(GsxFolderReader.Read(_temp.Root).Profiles);
    }

    [Fact]
    public void Reads_the_creator_of_a_profile()
        => Assert.Equal("LukSid", ReadProfile("LPMA.ini", "[General]\r\nCreator = LukSid \r\n").Creator);

    [Fact]
    public void A_profile_without_the_key_has_no_creator()
        => Assert.Null(ReadProfile("LPMA.ini", "[general]\r\nname=x").Creator);

    [Fact]
    public void A_creator_in_another_section_is_ignored()
        => Assert.Null(ReadProfile("LPMA.ini", "[other]\r\ncreator=X\r\n[general]\r\n").Creator);

    [Fact]
    public void An_empty_creator_is_none()
        => Assert.Null(ReadProfile("LPMA.ini", "[general]\r\ncreator =   ").Creator);

    [Fact]
    public void An_unreadable_profile_has_no_creator_and_is_still_listed()
    {
        var path = Path.Combine(_temp.Root, "LPMA.ini");
        File.WriteAllText(path, "[general]\r\ncreator=X\r\n");
        using var held = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var content = GsxFolderReader.Read(_temp.Root);
        var profile = Assert.Single(content.Profiles);

        Assert.True(content.Found);
        Assert.Null(profile.Creator);
    }
}
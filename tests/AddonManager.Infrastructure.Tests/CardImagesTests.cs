namespace AddonManager.Infrastructure.Tests;

public sealed class CardImagesTests : IDisposable
{
    private readonly TempFolder temp = new();

    private string Images => Path.Combine(temp.Root, "images");

    public void Dispose() => temp.Dispose();

    private string Source(string name, byte content)
    {
        var path = Path.Combine(temp.Root, name);
        File.WriteAllBytes(path, [content]);
        return path;
    }

    [Fact]
    public void The_copy_outlives_the_file_it_was_made_from()
    {
        var source = Source("Home.JPG", 1);

        var copy = CardImages.Keep(Images, source);
        File.Delete(source);

        Assert.Equal((Images, ".jpg"), (Path.GetDirectoryName(copy), Path.GetExtension(copy)));
        Assert.Equal([1], File.ReadAllBytes(copy));
        Assert.Equal([copy], Directory.GetFiles(Images));
    }

    [Fact]
    public void The_same_image_is_kept_once_and_another_with_the_same_name_does_not_replace_it()
    {
        var first = CardImages.Keep(Images, Source("a.png", 1));

        Assert.Equal(first, CardImages.Keep(Images, Source("b.png", 1)));
        Assert.Equal(first, CardImages.Keep(Images, first));
        Assert.NotEqual(first, CardImages.Keep(Images, Source("a.png", 2)));
        Assert.Equal([1], File.ReadAllBytes(first));
    }
}

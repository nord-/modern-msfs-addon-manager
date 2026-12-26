using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Core.Tests.Fakes;

namespace AddonManager.Core.Tests.State;

public class LibraryEditorTests
{
    private readonly InMemoryUserStateStore store = new();
    private readonly LibraryEditor editor;
    private readonly UserState state = new();

    public LibraryEditorTests() => editor = new LibraryEditor(store);

    [Fact]
    public void Add_appends_a_new_folder_normalised_and_saves()
    {
        editor.Add(state, @"D:\Lib\");

        Assert.Equal(@"D:\Lib", Assert.Single(state.Libraries).Path);
        Assert.Equal(1, store.SaveCount);
        Assert.Equal(@"D:\Lib", Assert.Single(store.Load().Libraries).Path);
    }

    [Fact]
    public void Add_of_a_known_folder_in_another_case_saves_nothing()
    {
        state.Libraries.Add(new LibraryRoot(@"D:\Lib"));

        editor.Add(state, @"d:\LIB");

        Assert.Single(state.Libraries);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public void Remove_drops_the_folder_and_saves()
    {
        state.Libraries.AddRange([new LibraryRoot(@"D:\Lib"), new LibraryRoot(@"D:\Other")]);

        editor.Remove(state, @"d:\lib\");

        Assert.Equal(@"D:\Other", Assert.Single(state.Libraries).Path);
        Assert.Equal(@"D:\Other", Assert.Single(store.Load().Libraries).Path);
    }

    [Fact]
    public void Remove_of_an_unknown_folder_saves_nothing()
    {
        state.Libraries.Add(new LibraryRoot(@"D:\Lib"));

        editor.Remove(state, @"D:\Nope");

        Assert.Single(state.Libraries);
        Assert.Equal(0, store.SaveCount);
    }
}

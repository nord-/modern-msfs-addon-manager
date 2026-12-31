using AddonManager.Core.Community;
using AddonManager.App.Session;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Sim2020;

namespace AddonManager.App.Tests.ViewModels;

internal sealed class FirstRunFakeSession : IAppSession
{
    public SessionView Current { get; set; } = new(SessionPhase.FirstRun, null, null, null);

    public event Action<SessionView>? Changed;

    public UserState State { get; } = new();

    public SimPaths? Paths { get; set; } = new(null, @"C:\Sim\Packages", @"C:\Sim\Packages\Community", @"C:\Sim\Packages\Official");

    public string DatabaseFile => "";

    public string? RootRefusal { get; set; }

    public List<string> RootsTried { get; } = [];

    public IReadOnlyList<LibraryRoot>? Completed { get; private set; }

    public bool TryUsePackagesRoot(string root, out string? refusal)
    {
        RootsTried.Add(root);
        refusal = RootRefusal;
        return refusal is null;
    }

    public Task CompleteFirstRunAsync(IReadOnlyList<LibraryRoot> libraries)
    {
        Completed = libraries;
        return Task.CompletedTask;
    }

    public Task DeleteDamagedFileAsync() => Task.CompletedTask;

    public Task RescanAsync(bool full) => Task.CompletedTask;

    public bool IsSimRunning => false;

    public Task ChangesDoneAsync() => Task.CompletedTask;

    public Func<string, string?>? Refuse { get; set; }

    public string? LibraryRefusal(string folder)
        => Refuse?.Invoke(folder);

    /// <summary>What <c>LinkedFolders</c> returns, and the lists it was asked with.</summary>
    public IReadOnlyList<LinkedFolder> Linked { get; set; } = [];

    public List<IReadOnlyList<string>> LinkedAskedWith { get; } = [];

    public IReadOnlyList<LinkedFolder> LinkedFolders(IReadOnlyList<string> libraries)
    {
        LinkedAskedWith.Add(libraries);
        return Linked;
    }

    public string? AddMessage { get; set; }

    public string? RemoveLibraryMessage { get; set; }

    public Task<string?> AddLibraryAsync(string path) => Task.FromResult(AddMessage);

    public Task<string?> RemoveLibraryAsync(string path) => Task.FromResult(RemoveLibraryMessage);

    public Task<string?> ShowGsxAsync(bool show) => Task.FromResult<string?>(null);

    public Task<string?> SetSimBriefNameAsync(string? name) => Task.FromResult<string?>(null);

    public Task<string?> SetFiltersAsync(Category section, IReadOnlyList<string> filters) => Task.FromResult<string?>(null);

    public Task<string?> ShowBuiltInAirportsAsync(bool show) => Task.FromResult<string?>(null);

    public Task<string?> SetCardsAsync(IReadOnlyList<CardRef> cards, bool on) => Task.FromResult<string?>(null);

    public Task<string?> RefreshCardAsync(CardRef card, bool full) => Task.FromResult<string?>(null);

    public Task<string?> SetGsxProfileAsync(string path, bool on) => Task.FromResult<string?>(null);

    public Task<string?> ImportGsxAsync(IReadOnlyList<string> files) => Task.FromResult<string?>(null);

    public Task<string?> UseCopyAsync(CardRef card, PackageName package, string copyPath) => Task.FromResult<string?>(null);

    public Task<string?> SwitchCardAsync(CardRef card) => Task.FromResult<string?>(null);

    public Task<string?> RemoveAsync(CardRef card, PackageKey package) => Task.FromResult<string?>(null);

    public IReadOnlyDictionary<AirportCode, Airport> Airports { get; } = new Dictionary<AirportCode, Airport>();

    public Task<string?> RenameAsync(CardRef card, string? name) => Task.FromResult<string?>(null);

    public Task<string?> SetImageAsync(CardRef card, string? path) => Task.FromResult<string?>(null);

    public Task<(CodeOutcome? Outcome, string? Message)> AddCodeAsync(CardRef card, string text) => Task.FromResult<(CodeOutcome?, string?)>((null, null));

    public Task<string?> RemoveCodeAsync(CardRef card, AirportCode code) => Task.FromResult<string?>(null);

    public Task<string?> AddTagAsync(CardRef card, string tag) => Task.FromResult<string?>(null);

    public Task<string?> RemoveTagAsync(CardRef card, string tag) => Task.FromResult<string?>(null);

    public Task<string?> RemoveTagEverywhereAsync(string tag) => Task.FromResult<string?>(null);

    public Task<string?> UnlinkBuiltInAsync(CardRef card) => Task.FromResult<string?>(null);

    public Task<string?> SwitchPackageAsync(CardRef card, PackageName package) => Task.FromResult<string?>(null);

    public Task<string?> SplitAsync(CardRef card, PackageKey package) => Task.FromResult<string?>(null);

    public Task<string?> MergeAsync(CardRef dragged, CardRef target) => Task.FromResult<string?>(null);


    public Task<string?> MoveToSectionAsync(CardRef card, Category section) => Task.FromResult<string?>(null);

    public void Publish(SessionView view)
    {
        Current = view;
        Changed?.Invoke(view);
    }
}

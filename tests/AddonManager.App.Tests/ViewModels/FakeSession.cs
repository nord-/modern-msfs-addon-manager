using AddonManager.Core.Community;
using AddonManager.App.Session;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Sim2020;

namespace AddonManager.App.Tests.ViewModels;

/// <summary>An <see cref="IAppSession"/> a test drives by hand: it sets <c>Current</c> and raises <c>Changed</c> itself, in any order.</summary>
internal sealed class FakeSession : IAppSession
{
    private SessionView current = new(SessionPhase.Starting, null, null, null);

    public SessionView Current
    {
        get
        {
            var view = current;
            Reads++;
            OnRead?.Invoke();
            return view;
        }
        set => current = value;
    }

    /// <summary>How many times <c>Current</c> was read.</summary>
    public int Reads { get; set; }

    /// <summary>Runs after <c>Current</c> was read, before the getter returns.</summary>
    public Action? OnRead { get; set; }

    public event Action<SessionView>? Changed;

    public UserState State { get; } = new();

    public SimPaths? Paths { get; set; }

    public string DatabaseFile { get; set; } = @"C:\Data\userdata.db";

    public List<bool> Rescans { get; } = [];

    /// <summary>How many times <c>DeleteDamagedFileAsync</c> was called.</summary>
    public int Deletes { get; private set; }

    public Task DeleteDamagedFileAsync()
    {
        Deletes++;
        return Task.CompletedTask;
    }

    public bool TryUsePackagesRoot(string root, out string? refusal)
    {
        refusal = null;
        return true;
    }

    public Task CompleteFirstRunAsync(IReadOnlyList<LibraryRoot> libraries) => Task.CompletedTask;

    public Task RescanAsync(bool full)
    {
        Rescans.Add(full);
        return Task.CompletedTask;
    }

    public bool IsSimRunning { get; set; }

    /// <summary>What <c>ChangesDoneAsync</c> returns.</summary>
    public Task ChangesDone { get; set; } = Task.CompletedTask;

    public Task ChangesDoneAsync() => ChangesDone;

    /// <summary>What <c>LibraryRefusal</c> returns; a test can return the "can't be read" text.</summary>
    public Func<string, string?>? Refuse { get; set; }

    public string? LibraryRefusal(string folder) => Refuse?.Invoke(folder);

    /// <summary>What <c>LinkedFolders</c> returns, and the lists it was asked with.</summary>
    public IReadOnlyList<LinkedFolder> Linked { get; set; } = [];

    public List<IReadOnlyList<string>> LinkedAskedWith { get; } = [];

    public IReadOnlyList<LinkedFolder> LinkedFolders(IReadOnlyList<string> libraries)
    {
        LinkedAskedWith.Add(libraries);
        return Linked;
    }

    /// <summary>The path of each <c>AddLibraryAsync</c> call.</summary>
    public List<string> LibrariesAdded { get; } = [];

    /// <summary>What <c>AddLibraryAsync</c> returns.</summary>
    public string? AddMessage { get; set; }

    public Task<string?> AddLibraryAsync(string path)
    {
        LibrariesAdded.Add(path);
        return Task.FromResult(AddMessage);
    }

    /// <summary>The path of each <c>RemoveLibraryAsync</c> call.</summary>
    public List<string> LibrariesRemoved { get; } = [];

    /// <summary>What <c>RemoveLibraryAsync</c> returns.</summary>
    public string? RemoveLibraryMessage { get; set; }

    public Task<string?> RemoveLibraryAsync(string path)
    {
        LibrariesRemoved.Add(path);
        return Task.FromResult(RemoveLibraryMessage);
    }

    /// <summary>What each <c>ShowGsxAsync</c> call asked for.</summary>
    public List<bool> GsxShown { get; } = [];

    /// <summary>What <c>ShowGsxAsync</c> returns.</summary>
    public string? ShowGsxMessage { get; set; }

    public Task<string?> ShowGsxAsync(bool show)
    {
        GsxShown.Add(show);
        return Task.FromResult(ShowGsxMessage);
    }

    /// <summary>The name of each <c>SetSimBriefNameAsync</c> call.</summary>
    public List<string?> SimBriefNames { get; } = [];

    /// <summary>What <c>SetSimBriefNameAsync</c> returns.</summary>
    public string? SimBriefNameMessage { get; set; }

    public Task<string?> SetSimBriefNameAsync(string? name)
    {
        SimBriefNames.Add(name);
        return Task.FromResult(SimBriefNameMessage);
    }

    /// <summary>The arguments of each <c>SetFiltersAsync</c> call.</summary>
    public List<(Category Section, IReadOnlyList<string> Filters)> FiltersSet { get; } = [];

    /// <summary>What <c>SetFiltersAsync</c> returns.</summary>
    public string? FiltersMessage { get; set; }

    /// <summary>When set, <c>SetFiltersAsync</c> records the call and returns this task instead of <c>FiltersMessage</c>.</summary>
    public TaskCompletionSource<string?>? FiltersHold { get; set; }

    public Task<string?> SetFiltersAsync(Category section, IReadOnlyList<string> filters)
    {
        FiltersSet.Add((section, filters));
        return FiltersHold?.Task ?? Task.FromResult(FiltersMessage);
    }

    /// <summary>What each <c>ShowBuiltInAirportsAsync</c> call asked for; it returns <c>FiltersMessage</c>.</summary>
    public List<bool> BuiltInShown { get; } = [];

    public Task<string?> ShowBuiltInAirportsAsync(bool show)
    {
        BuiltInShown.Add(show);
        return Task.FromResult(FiltersMessage);
    }

    /// <summary>The cards of each <c>SetCardsAsync</c> call that turns on.</summary>
    public List<IReadOnlyList<CardRef>> TurnedOn { get; } = [];

    /// <summary>The cards of each <c>SetCardsAsync</c> call that turns off.</summary>
    public List<IReadOnlyList<CardRef>> TurnedOff { get; } = [];

    /// <summary>What <c>SetCardsAsync</c> returns.</summary>
    public string? TurnOnMessage { get; set; }

    public Task<string?> SetCardsAsync(IReadOnlyList<CardRef> cards, bool on)
    {
        (on ? TurnedOn : TurnedOff).Add(cards);
        return Task.FromResult(TurnOnMessage);
    }

    /// <summary>The card and mode of each <c>RefreshCardAsync</c> call.</summary>
    public List<(CardRef Card, bool Full)> Refreshed { get; } = [];

    /// <summary>What <c>RefreshCardAsync</c> returns.</summary>
    public string? RefreshMessage { get; set; }

    public Task<string?> RefreshCardAsync(CardRef card, bool full)
    {
        Refreshed.Add((card, full));
        return Task.FromResult(RefreshMessage);
    }

    /// <summary>The arguments of each <c>SetGsxProfileAsync</c> call.</summary>
    public List<(string Path, bool On)> ProfilesSet { get; } = [];

    public Task<string?> SetGsxProfileAsync(string path, bool on)
    {
        ProfilesSet.Add((path, on));
        return Task.FromResult<string?>(null);
    }

    /// <summary>The files of each <c>ImportGsxAsync</c> call.</summary>
    public List<IReadOnlyList<string>> Imported { get; } = [];

    /// <summary>What <c>ImportGsxAsync</c> returns.</summary>
    public string? ImportMessage { get; set; }

    public Task<string?> ImportGsxAsync(IReadOnlyList<string> files)
    {
        Imported.Add(files);
        return Task.FromResult(ImportMessage);
    }

    /// <summary>The card of each <c>SwitchCardAsync</c> call.</summary>
    public List<CardRef> Switched { get; } = [];

    /// <summary>What <c>SwitchCardAsync</c> returns.</summary>
    public string? SwitchMessage { get; set; }

    /// <summary>Runs inside <c>SwitchCardAsync</c> before it returns; a test throws or changes <c>IsSimRunning</c> here.</summary>
    public Action<CardRef>? OnSwitch { get; set; }

    /// <summary>The card, Package and copy of each <c>UseCopyAsync</c> call.</summary>
    public List<(CardRef Card, PackageName Package, string Path)> CopiesUsed { get; } = [];

    public Task<string?> UseCopyAsync(CardRef card, PackageName package, string copyPath)
    {
        CopiesUsed.Add((card, package, copyPath));
        return Task.FromResult<string?>(null);
    }

    /// <summary>The Package of each <c>SwitchPackageAsync</c> call.</summary>
    public List<PackageName> PackagesSwitched { get; } = [];

    public Task<string?> SwitchPackageAsync(CardRef card, PackageName package)
    {
        PackagesSwitched.Add(package);
        return Task.FromResult<string?>(null);
    }

    public Task<string?> SwitchCardAsync(CardRef card)
    {
        Switched.Add(card);
        OnSwitch?.Invoke(card);
        return Task.FromResult(SwitchMessage);
    }

    /// <summary>The card and Package of each <c>RemoveAsync</c> call.</summary>
    public List<(CardRef Card, PackageKey Package)> Removed { get; } = [];

    /// <summary>What <c>RemoveAsync</c> returns.</summary>
    public string? RemoveMessage { get; set; }

    public Task<string?> RemoveAsync(CardRef card, PackageKey package)
    {
        Removed.Add((card, package));
        return Task.FromResult(RemoveMessage);
    }

    public IReadOnlyDictionary<AirportCode, Airport> Airports { get; set; } = new Dictionary<AirportCode, Airport>();

    /// <summary>The card and name of each <c>RenameAsync</c> call.</summary>
    public List<(CardRef Card, string? Name)> Renamed { get; } = [];

    /// <summary>What <c>RenameAsync</c> returns.</summary>
    public string? RenameMessage { get; set; }

    /// <summary>When set, <c>RenameAsync</c> records the call and returns this task instead of <c>RenameMessage</c>.</summary>
    public TaskCompletionSource<string?>? RenameHold { get; set; }

    public Task<string?> RenameAsync(CardRef card, string? name)
    {
        Renamed.Add((card, name));
        return RenameHold?.Task ?? Task.FromResult(RenameMessage);
    }

    /// <summary>The card and path of each <c>SetImageAsync</c> call.</summary>
    public List<(CardRef Card, string? Path)> ImagesSet { get; } = [];

    /// <summary>What <c>SetImageAsync</c> returns.</summary>
    public string? SetImageMessage { get; set; }

    public Task<string?> SetImageAsync(CardRef card, string? path)
    {
        ImagesSet.Add((card, path));
        return Task.FromResult(SetImageMessage);
    }

    /// <summary>The card and text of each <c>AddCodeAsync</c> call.</summary>
    public List<(CardRef Card, string Text)> CodesAdded { get; } = [];

    /// <summary>What <c>AddCodeAsync</c> returns.</summary>
    public (CodeOutcome? Outcome, string? Message) AddCodeResult { get; set; } = (new CodeOutcome(CodeResult.Added), null);

    public Task<(CodeOutcome? Outcome, string? Message)> AddCodeAsync(CardRef card, string text)
    {
        CodesAdded.Add((card, text));
        return Task.FromResult(AddCodeResult);
    }

    /// <summary>The card and ICAO code of each <c>RemoveCodeAsync</c> call.</summary>
    public List<(CardRef Card, AirportCode Code)> CodesRemoved { get; } = [];

    /// <summary>What <c>RemoveCodeAsync</c> returns.</summary>
    public string? RemoveCodeMessage { get; set; }

    public Task<string?> RemoveCodeAsync(CardRef card, AirportCode code)
    {
        CodesRemoved.Add((card, code));
        return Task.FromResult(RemoveCodeMessage);
    }

    /// <summary>The card and tag of each <c>AddTagAsync</c> call.</summary>
    public List<(CardRef Card, string Tag)> TagsAdded { get; } = [];

    /// <summary>What <c>AddTagAsync</c> returns.</summary>
    public string? AddTagMessage { get; set; }

    public Task<string?> AddTagAsync(CardRef card, string tag)
    {
        TagsAdded.Add((card, tag));
        return Task.FromResult(AddTagMessage);
    }

    /// <summary>The card and tag of each <c>RemoveTagAsync</c> call.</summary>
    public List<(CardRef Card, string Tag)> TagsRemoved { get; } = [];

    public Task<string?> RemoveTagAsync(CardRef card, string tag)
    {
        TagsRemoved.Add((card, tag));
        return Task.FromResult<string?>(null);
    }

    /// <summary>The tag of each <c>RemoveTagEverywhereAsync</c> call.</summary>
    public List<string> TagsRemovedEverywhere { get; } = [];

    /// <summary>What <c>RemoveTagEverywhereAsync</c> returns.</summary>
    public string? RemoveTagMessage { get; set; }

    public Task<string?> RemoveTagEverywhereAsync(string tag)
    {
        TagsRemovedEverywhere.Add(tag);
        return Task.FromResult(RemoveTagMessage);
    }

    public Task<string?> UnlinkBuiltInAsync(CardRef card) => Task.FromResult<string?>(null);

    /// <summary>The card and Package of each <c>SplitAsync</c> call.</summary>
    public List<(CardRef Card, PackageKey Package)> Splits { get; } = [];

    /// <summary>What <c>SplitAsync</c> returns.</summary>
    public string? SplitMessage { get; set; }

    public Task<string?> SplitAsync(CardRef card, PackageKey package)
    {
        Splits.Add((card, package));
        return Task.FromResult(SplitMessage);
    }

    /// <summary>The dragged and target card of each <c>MergeAsync</c> call.</summary>
    public List<(CardRef Dragged, CardRef Target)> Merges { get; } = [];

    /// <summary>What <c>MergeAsync</c> returns.</summary>
    public string? MergeMessage { get; set; }

    public Task<string?> MergeAsync(CardRef dragged, CardRef target)
    {
        Merges.Add((dragged, target));
        return Task.FromResult(MergeMessage);
    }

    /// <summary>The card and section of each <c>MoveToSectionAsync</c> call.</summary>
    public List<(CardRef Card, Category Section)> SectionMoves { get; } = [];

    /// <summary>What <c>MoveToSectionAsync</c> returns.</summary>
    public string? MoveToSectionMessage { get; set; }

    public Task<string?> MoveToSectionAsync(CardRef card, Category section)
    {
        SectionMoves.Add((card, section));
        return Task.FromResult(MoveToSectionMessage);
    }

    public void Raise(SessionView view) => Changed?.Invoke(view);
}

/// <summary>Builders for cards and boards.</summary>
internal static class Boards
{
    public static AirportCode Code(string value) => AirportCode.TryParse(value, out var code) ? code : throw new ArgumentException(value);

    public static CardPackage Package(string name) => new(
        PackageKind.Folder, new PackageName(name), name, @"C:\Lib\" + name, null, null, PackageSource.Library, Presence.Found, LockReason.None,
        null, [], [], true, true, false);

    public static Card Card(
        long id,
        string name,
        Category section = Category.Scenery,
        CardTab tab = CardTab.Airports,
        string[]? codes = null,
        string? image = null,
        CardState state = CardState.On,
        string[]? packages = null,
        string[]? designators = null,
        IReadOnlyList<BuiltInPart>? builtIns = null)
        => new(
            id,
            section,
            tab,
            name,
            image,
            [.. (codes ?? []).Select(Code)],
            null,
            [.. (packages ?? [name]).Select(Package)],
            designators ?? [],
            state,
            builtIns ?? []);

    public static Board Board(params Card[] cards) => new(cards);

    public static AirportRing Ring(string code, string? name = null, long? cardId = null)
        => new(Code(code), name, new GeoPoint(1, 1), RingColor.Blue, false, cardId);

    public static SessionView Ready(Board board, ScanProgress? progress = null, string? error = null) => new(SessionPhase.Ready, board, progress, error);
}

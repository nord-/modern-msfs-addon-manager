using AddonManager.App.Session;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AddonManager.App.ViewModels;

/// <summary>Settings: the Libraries per section, added and removed through the session, and the link coverage.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly IAppSession session;
    private readonly Action<Action> post;
    private readonly Func<string?> pickFolder;
    private IReadOnlyList<LibraryRoot>? lastLibraries;
    private object? lastCoverage;
    private int queued;

    [ObservableProperty]
    private IReadOnlyList<string> scenery = [];

    [ObservableProperty]
    private IReadOnlyList<string> aircraft = [];

    [ObservableProperty]
    private IReadOnlyList<string> other = [];

    /// <summary>The refusal or failed save of the last command; the next command that succeeds clears it.</summary>
    [ObservableProperty]
    private string? message;

    [ObservableProperty]
    private string? packagesRoot;

    [ObservableProperty]
    private string databaseFile = "";

    [ObservableProperty]
    private string? coverage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotCovered))]
    private IReadOnlyList<string> notCovered = [];

    /// <summary>Whether the "Not covered" list has entries; a view binds its visibility to this, not to the list's Count.</summary>
    public bool HasNotCovered => NotCovered.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotCounted))]
    private IReadOnlyList<string> notCounted = [];

    /// <summary>Whether the "Not counted" list has entries; a view binds its visibility to this, not to the list's Count.</summary>
    public bool HasNotCounted => NotCounted.Count > 0;

    public SettingsViewModel(IAppSession session, Action<Action> post, Func<string?> pickFolder)
    {
        this.session = session;
        this.post = post;
        this.pickFolder = pickFolder;

        session.Changed += OnSessionChanged;
        Apply(session.Current);
    }

    [RelayCommand]
    private Task AddScenery() => AddAsync(Category.Scenery);

    [RelayCommand]
    private Task AddAircraft() => AddAsync(Category.Aircraft);

    [RelayCommand]
    private Task AddOther() => AddAsync(Category.Other);

    [RelayCommand]
    private Task RemoveScenery(string folder) => RemoveAsync(folder, Category.Scenery);

    [RelayCommand]
    private Task RemoveAircraft(string folder) => RemoveAsync(folder, Category.Aircraft);

    [RelayCommand]
    private Task RemoveOther(string folder) => RemoveAsync(folder, Category.Other);

    private async Task AddAsync(Category section)
    {
        if (pickFolder() is { } folder)
            Message = await session.AddLibraryAsync(folder, section);
    }

    private async Task RemoveAsync(string folder, Category section)
        => Message = await session.RemoveLibraryAsync(folder, section);

    private void OnSessionChanged(SessionView _)
    {
        // Reads session.Current on the UI thread, never the event's argument; the flag is cleared before the read so a later event posts again.
        if (Interlocked.Exchange(ref queued, 1) != 0)
            return;

        post(() =>
        {
            Interlocked.Exchange(ref queued, 0);
            Apply(session.Current);
        });
    }

    private void Apply(SessionView view)
    {
        var librariesChanged = !ReferenceEquals(view.Libraries, lastLibraries);
        var coverageChanged = !ReferenceEquals(view.Coverage, lastCoverage);
        if (!librariesChanged && !coverageChanged)
            return;

        lastLibraries = view.Libraries;
        lastCoverage = view.Coverage;
        Scenery = Folders(view.Libraries, Category.Scenery);
        Aircraft = Folders(view.Libraries, Category.Aircraft);
        Other = Folders(view.Libraries, Category.Other);
        PackagesRoot = session.Paths?.PackagesPath;
        DatabaseFile = session.DatabaseFile;
        if (view.Coverage is { } report)
        {
            var text = CoverageText.From(report);
            Coverage = text.Summary;
            NotCovered = text.NotCovered;
            NotCounted = text.NotCounted;
        }
        else
        {
            Coverage = null;
            NotCovered = [];
            NotCounted = [];
        }
    }

    private static IReadOnlyList<string> Folders(IReadOnlyList<LibraryRoot> libraries, Category section)
        => [.. libraries.Where(l => l.IsRegisteredFor(section)).Select(l => l.Path)];
}

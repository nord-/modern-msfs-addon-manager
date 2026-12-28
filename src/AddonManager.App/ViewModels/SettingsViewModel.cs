using System.Reflection;
using AddonManager.App.Session;
using AddonManager.Core.Packages;
using AddonManager.Sim2020;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AddonManager.App.ViewModels;

/// <summary>Settings: the Libraries, added and removed through the session, the folders Community links into, GSX on or off and About.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly IAppSession session;
    private readonly Action<Action> post;
    private readonly Func<string?> pickFolder;
    private IReadOnlyList<LibraryRoot>? lastLibraries;
    private SimPaths? lastPaths;
    private int queued;

    [ObservableProperty]
    private IReadOnlyList<string> libraries = [];

    /// <summary>The refusal or failed save of the last command; the next command that succeeds clears it.</summary>
    [ObservableProperty]
    private string? message;

    [ObservableProperty]
    private IReadOnlyList<LinkedFolderRow> linkedFolders = [];

    [ObservableProperty]
    private bool showGsx = true;

    [ObservableProperty]
    private string databaseFile = "";

    public SettingsViewModel(IAppSession session, Action<Action> post, Func<string?> pickFolder)
    {
        this.session = session;
        this.post = post;
        this.pickFolder = pickFolder;

        session.Changed += OnSessionChanged;
        Apply(session.Current);
    }

    public string Version { get; } = typeof(SettingsViewModel).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    [RelayCommand]
    private async Task AddAsync()
    {
        if (pickFolder() is { } folder)
            Message = await session.AddLibraryAsync(folder);
    }

    [RelayCommand]
    private async Task AddLinkedAsync(string folder)
        => Message = await session.AddLibraryAsync(folder);

    [RelayCommand]
    private async Task RemoveAsync(string folder)
        => Message = await session.RemoveLibraryAsync(folder);

    /// <summary>The GSX switch, bound OneWay like a card's switch: it always raises the property, so a refused click snaps back.</summary>
    [RelayCommand]
    private async Task ToggleGsxAsync()
    {
        Message = await session.ShowGsxAsync(!ShowGsx);
        Apply(session.Current);
        OnPropertyChanged(nameof(ShowGsx));
    }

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
        ShowGsx = view.Board?.ShowsGsx ?? true;

        // Community can only be read once the Packages root is known, which can be after the list was first published.
        if (ReferenceEquals(view.Libraries, lastLibraries) && session.Paths == lastPaths)
            return;

        lastPaths = session.Paths;

        lastLibraries = view.Libraries;
        Libraries = [.. view.Libraries.Select(l => l.Path)];
        LinkedFolders = LinkedFolderRow.From(session.LinkedFolders(Libraries));
        DatabaseFile = session.DatabaseFile;
    }
}

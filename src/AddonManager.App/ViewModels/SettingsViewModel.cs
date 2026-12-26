using AddonManager.App.Session;
using AddonManager.Core.Packages;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AddonManager.App.ViewModels;

/// <summary>Settings: the Libraries, added and removed through the session.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly IAppSession session;
    private readonly Action<Action> post;
    private readonly Func<string?> pickFolder;
    private IReadOnlyList<LibraryRoot>? lastLibraries;
    private int queued;

    [ObservableProperty]
    private IReadOnlyList<string> libraries = [];

    /// <summary>The refusal or failed save of the last command; the next command that succeeds clears it.</summary>
    [ObservableProperty]
    private string? message;

    [ObservableProperty]
    private string? packagesRoot;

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

    [RelayCommand]
    private async Task AddAsync()
    {
        if (pickFolder() is { } folder)
            Message = await session.AddLibraryAsync(folder);
    }

    [RelayCommand]
    private async Task RemoveAsync(string folder)
        => Message = await session.RemoveLibraryAsync(folder);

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
        if (ReferenceEquals(view.Libraries, lastLibraries))
            return;

        lastLibraries = view.Libraries;
        Libraries = [.. view.Libraries.Select(l => l.Path)];
        PackagesRoot = session.Paths?.PackagesPath;
        DatabaseFile = session.DatabaseFile;
    }
}

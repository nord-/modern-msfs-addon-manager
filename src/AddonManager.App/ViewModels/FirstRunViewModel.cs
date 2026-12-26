using System.Collections.ObjectModel;
using AddonManager.App.Session;
using AddonManager.Core.Packages;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AddonManager.App.ViewModels;

/// <summary>The first-run screen: pick the Packages root when it is unknown, add Library folders, press Done.</summary>
public sealed partial class FirstRunViewModel : ObservableObject
{
    private readonly IAppSession session;
    private readonly Action<Action> post;
    private readonly Func<string?> pickFolder;
    private int queued;
    private int pendingAdds;

    [ObservableProperty]
    private bool needsPackagesRoot;

    [ObservableProperty]
    private string? rootRefusal;

    [ObservableProperty]
    private string? libraryRefusal;

    [ObservableProperty]
    private string? startError;

    [ObservableProperty]
    private IReadOnlyList<LinkedFolderRow> linkedFolders = [];

    public FirstRunViewModel(IAppSession session, Action<Action> post, Func<string?> pickFolder)
    {
        this.session = session;
        this.post = post;
        this.pickFolder = pickFolder;

        Libraries.CollectionChanged += (_, _) =>
        {
            DoneCommand.NotifyCanExecuteChanged();
            ReadLinkedFolders();
        };

        session.Changed += OnSessionChanged;
        Apply(session.Current);
        ReadLinkedFolders();
    }

    public ObservableCollection<string> Libraries { get; } = [];

    [RelayCommand]
    private void PickPackagesRoot()
    {
        var folder = pickFolder();
        if (folder is null)
            return;

        RootRefusal = session.TryUsePackagesRoot(folder, out var refusal) ? null : refusal;
    }

    [RelayCommand(CanExecute = nameof(CanDone))]
    private Task DoneAsync() => session.CompleteFirstRunAsync([.. Libraries.Select(p => new LibraryRoot(p))]);

    // Not while a readability check runs: a folder whose check is still pending would be missing from the list Done takes.
    private bool CanDone() => pendingAdds == 0 && Libraries.Count > 0;

    // One readability check at a time: the checks finish in any order, and the order of the list is the Library priority.
    private bool CanAdd() => pendingAdds == 0;

    private void PendingChanged()
    {
        DoneCommand.NotifyCanExecuteChanged();
        AddCommand.NotifyCanExecuteChanged();
        AddLinkedCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private Task AddAsync() => pickFolder() is { } folder ? AddFolderAsync(folder) : Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private Task AddLinkedAsync(string folder) => AddFolderAsync(folder);

    private async Task AddFolderAsync(string folder)
    {
        if (session.Paths is null)
            return;

        // A folder already listed is ignored without a readability check.
        if (Libraries.Any(f => PathNormalizer.AreEqual(f, folder)))
            return;

        // The readability check can block for tens of seconds on a share that is down: never on the UI thread.
        pendingAdds++;
        PendingChanged();
        string? refusal;
        try
        {
            refusal = await Task.Run(() => session.LibraryRefusal(folder));
        }
        finally
        {
            pendingAdds--;
            PendingChanged();
        }

        LibraryRefusal = refusal;
        if (refusal is null && !Libraries.Any(f => PathNormalizer.AreEqual(f, folder)))
            Libraries.Add(folder);
    }

    [RelayCommand]
    private void Remove(string folder)
    {
        if (Libraries.FirstOrDefault(f => PathNormalizer.AreEqual(f, folder)) is { } existing)
            Libraries.Remove(existing);
    }

    private void ReadLinkedFolders() => LinkedFolders = LinkedFolderRow.From(session.LinkedFolders([.. Libraries]));

    private void OnSessionChanged(SessionView _)
    {
        // Reads session.Current on the UI thread, never the event's argument; the flag is cleared before the read so a later event posts again.
        if (Interlocked.Exchange(ref queued, 1) != 0)
            return;

        post(() =>
        {
            Interlocked.Exchange(ref queued, 0);
            Apply(session.Current);
            // The Packages root may just have been picked, and Community is only readable from then on.
            if (session.Current.Phase == SessionPhase.FirstRun)
                ReadLinkedFolders();
        });
    }

    private void Apply(SessionView view)
    {
        NeedsPackagesRoot = view.Phase == SessionPhase.NeedsPackagesRoot;
        StartError = view.Error;
    }
}

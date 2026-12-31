using System.Reflection;
using AddonManager.App.Session;
using AddonManager.Core.Cards;
using AddonManager.Core.Packages;
using AddonManager.Sim2020;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AddonManager.App.ViewModels;

/// <summary>Settings: the Libraries, added and removed through the session, the folders Community links into, GSX on or off, the tags and About.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly IAppSession session;
    private readonly Action<Action> post;
    private readonly Func<string?> pickFolder;
    private readonly Func<string, string, bool, Task<bool>> confirm;
    private Board? lastBoard;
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

    /// <summary>A scan runs with the Library list and the GSX setting as they were, so both are locked until it is done.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand), nameof(AddLinkedCommand), nameof(RemoveCommand), nameof(ToggleGsxCommand))]
    private bool isScanning;

    /// <summary>Every tag a card has, by name (#69).</summary>
    [ObservableProperty]
    private IReadOnlyList<string> tags = [];

    [ObservableProperty]
    private string databaseFile = "";

    /// <summary>The field's text; the stored name replaces it only while it has not been typed over.</summary>
    [ObservableProperty]
    private string? simBriefName;

    private string? storedSimBriefName;
    private Task saving = Task.CompletedTask;

    /// <param name="confirm">As <c>DialogServices.Confirm</c>.</param>
    public SettingsViewModel(IAppSession session, Action<Action> post, Func<string?> pickFolder, Func<string, string, bool, Task<bool>> confirm)
    {
        this.confirm = confirm;
        this.session = session;
        this.post = post;
        this.pickFolder = pickFolder;

        session.Changed += OnSessionChanged;
        Apply(session.Current);
    }

    public string Version { get; } = typeof(SettingsViewModel).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    private bool CanChangeFolders => !IsScanning;

    [RelayCommand(CanExecute = nameof(CanChangeFolders))]
    private async Task AddAsync()
    {
        if (pickFolder() is { } folder)
            Message = await session.AddLibraryAsync(folder);
    }

    [RelayCommand(CanExecute = nameof(CanChangeFolders))]
    private async Task AddLinkedAsync(string folder)
        => Message = await session.AddLibraryAsync(folder);

    [RelayCommand(CanExecute = nameof(CanChangeFolders))]
    private async Task RemoveAsync(string folder)
        => Message = await session.RemoveLibraryAsync(folder);

    /// <summary>Removes a tag from every card, after a Yes: it cannot be undone.</summary>
    [RelayCommand]
    private async Task RemoveTagAsync(string tag)
    {
        var count = lastBoard is null ? 0 : CardTagsOf(lastBoard).Count(t => t.Contains(tag, StringComparer.OrdinalIgnoreCase));
        if (await confirm("Remove tag", $"Remove the tag {tag} from {count} {(count == 1 ? "add-on" : "add-ons")}?", true))
            Message = await session.RemoveTagEverywhereAsync(tag);
    }

    /// <summary>The GSX switch, bound OneWay like a card's switch: it always raises the property, so a refused click snaps back.</summary>
    [RelayCommand(CanExecute = nameof(CanChangeFolders))]
    private async Task ToggleGsxAsync()
    {
        Message = await session.ShowGsxAsync(!ShowGsx);
        Apply(session.Current);
        OnPropertyChanged(nameof(ShowGsx));
    }

    /// <summary>Sent when the field is left or on Enter; a text that would store the same name saves nothing.</summary>
    [RelayCommand]
    private Task SaveSimBriefNameAsync(string? name) => saving = SaveAfterAsync(saving, name);

    /// <summary>One save at a time, in the order they were asked for.</summary>
    private async Task SaveAfterAsync(Task previous, string? name)
    {
        await previous;
        if ((name?.Trim() ?? "") == (session.State.SimBriefName ?? ""))
            return;

        Message = await session.SetSimBriefNameAsync(name);
        Apply(session.Current);
    }

    private void ShowSimBriefName()
    {
        var stored = session.State.SimBriefName;
        var typed = SimBriefName?.Trim() ?? "";
        if (typed == (storedSimBriefName ?? "") || typed == (stored ?? ""))
            SimBriefName = stored;
        storedSimBriefName = stored;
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

    /// <summary>The tags of each card, also of one that is not shown.</summary>
    private static IEnumerable<IReadOnlyList<string>> CardTagsOf(Board board) => board.Cards.Select(c => c.Tags).Concat(board.HiddenTags);

    private void Apply(SessionView view)
    {
        IsScanning = view.IsScanning;
        ShowGsx = view.Board?.ShowsGsx ?? true;
        if (view.Board is { } board && !ReferenceEquals(board, lastBoard))
        {
            lastBoard = board;
            string[] now = [.. CardTagsOf(board).SelectMany(t => t).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)];
            // The same tags keep their rows, and with them the keyboard focus.
            if (!now.SequenceEqual(Tags))
                Tags = now;
        }

        ShowSimBriefName();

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

using System.Collections.ObjectModel;
using AddonManager.App.Session;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Linking;
using AddonManager.Core.Packages;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AddonManager.App.ViewModels;

/// <summary>
/// The card dialog: the header (name, image; <c>CardDialogViewModel.Header.cs</c>), the tags (<c>CardDialogViewModel.Tags.cs</c>), the card's switch, the Package rows with Remove, Split and
/// Use this copy, the built-in rows and the GSX section. The view binds <c>IsChecked</c> OneWay to <see cref="SwitchOn"/> and lets the click run <see cref="ToggleCommand"/>;
/// the command always raises <c>PropertyChanged(SwitchOn)</c> when it completes, so a toggle that changed nothing snaps back.
/// Every command that sends a change to the session calls <c>changeStarting</c> right before it sends, which clears the banner's notice;
/// every refusal goes back to the banner through <c>notice</c>.
/// </summary>
public sealed partial class CardDialogViewModel : ObservableObject
{
    private readonly IAppSession session;
    private readonly DialogServices services;
    private readonly Action<string> notice;
    private readonly Action changeStarting;
    private CardRef cardRef;
    private Card card = null!;

    [ObservableProperty]
    private IReadOnlyList<BuiltInRow> builtIns = [];

    [ObservableProperty]
    private GsxSectionViewModel gsx = null!;

    /// <param name="notice">Shows a refusal as a banner line.</param>
    /// <param name="changeStarting">Runs right before each change is sent to the session.</param>
    public CardDialogViewModel(IAppSession session, Board board, CardRef card, DialogServices services, Action<string> notice, Action changeStarting)
    {
        this.session = session;
        this.services = services;
        this.notice = notice;
        this.changeStarting = changeStarting;
        cardRef = card;
        ToggleCommand = new AsyncRelayCommand(ToggleAsync);
        RemoveCommand = new AsyncRelayCommand<PackageRowViewModel>(RemoveAsync, row => row is { CanRemove: true });
        SplitCommand = new AsyncRelayCommand<PackageRowViewModel>(SplitAsync, row => row is { CanSplit: true } && CanSplit);
        UseCopyCommand = new AsyncRelayCommand<PackageRowViewModel>(UseCopyAsync, row => row is { CanUse: true });
        SwitchPackageCommand = new AsyncRelayCommand<PackageRowViewModel>(SwitchPackageAsync, row => row is { CanSwitch: true });
        UnlinkCommand = new AsyncRelayCommand(() => SendAsync(() => session.UnlinkBuiltInAsync(cardRef)));
        SetImageCommand = new AsyncRelayCommand<string?>(SetImageAsync);
        ChooseImageCommand = new AsyncRelayCommand(ChooseImageAsync);
        AddCodeCommand = new AsyncRelayCommand(AddSelectedOrTypedAsync);
        PickSuggestionCommand = new AsyncRelayCommand<Airport>(PickSuggestionAsync);
        RemoveCodeCommand = new AsyncRelayCommand<AirportCode>(RemoveCodeAsync);
        SearchCommand = new RelayCommand(Search);
        ToggleProfileCommand = new AsyncRelayCommand<GsxProfileRow>(row => SendAsync(() => session.SetGsxProfileAsync(row!.Path, !row.On)));
        AddTagCommand = new AsyncRelayCommand(() => AddTagAsync(SelectedTagSuggestion ?? TagText));
        PickTagCommand = new AsyncRelayCommand<string>(AddTagAsync);
        RemoveTagCommand = new AsyncRelayCommand<string>(tag => SendAsync(() => session.RemoveTagAsync(cardRef, tag!)));
        RefreshCommand = new AsyncRelayCommand(() => SendAsync(() => session.RefreshCardAsync(cardRef, full: true)));
        if (!Update(board))
            throw new ArgumentException("The card is not on the board.", nameof(card));
    }

    /// <summary>The card's Packages other than GSX profiles, which the GSX part lists.</summary>
    public ObservableCollection<PackageRowViewModel> Rows { get; } = [];

    /// <summary>Split needs at least two Packages that are not GSX profiles; copies of one Package count once.</summary>
    public bool CanSplit => card.Packages.Count(p => p.Kind != PackageKind.GsxProfile) >= 2;

    public bool OnlyOneCanBeOn => card.Packages.Any(p => p.Copies.Count > 1);

    public bool SwitchOn => CardSwitch.IsOn(card);

    /// <summary>Whether the card has a switch at all: not when nothing on it can be switched.</summary>
    public bool HasSwitch => CardSwitch.HasSwitchable(card);

    public IAsyncRelayCommand ToggleCommand { get; }

    /// <summary>Forgets a Not found Package.</summary>
    public IAsyncRelayCommand<PackageRowViewModel> RemoveCommand { get; }

    public IAsyncRelayCommand<PackageRowViewModel> SplitCommand { get; }

    public IAsyncRelayCommand UnlinkCommand { get; }

    public IAsyncRelayCommand<PackageRowViewModel> SwitchPackageCommand { get; }

    public IAsyncRelayCommand<PackageRowViewModel> UseCopyCommand { get; }

    /// <summary>The refresh button: reads everything on the card again (#47).</summary>
    public IAsyncRelayCommand RefreshCommand { get; }

    /// <summary>The switch of a GSX profile row (#53).</summary>
    public IAsyncRelayCommand<GsxProfileRow> ToggleProfileCommand { get; }

    /// <summary>Opens the GSX search link of the card's first code.</summary>
    public IRelayCommand SearchCommand { get; }

    /// <summary>
    /// Shows the card as it is on <paramref name="board"/>; <c>false</c> when the card is gone. A name box that has focus or holds
    /// changed text is kept.
    /// </summary>
    public bool Update(Board board)
    {
        if (cardRef.In(board) is not { } found)
            return false;

        card = found;
        cardRef = CardRef.Of(found);
        RefreshName();
        RefreshImages();
        Rows.Clear();
        foreach (var package in found.Packages.Where(p => p.Kind != PackageKind.GsxProfile))
        {
            // One row per copy when there are several, the one in use first.
            if (package.Copies.Count < 2)
                Rows.Add(new PackageRowViewModel(package, null));
            else
                foreach (var copy in package.Copies.OrderByDescending(c => PathNormalizer.AreEqual(c.Path, package.Path)))
                    Rows.Add(new PackageRowViewModel(package, copy));
        }

        RefreshTags(board);
        BuiltIns = [.. found.BuiltIns.Select(BuiltInRow.Of)];
        Gsx = board.ShowsGsx ? GsxSectionViewModel.Build(found) : GsxSectionViewModel.Hidden;
        Refresh();
        return true;
    }

    /// <summary>The card was just opened: what changed since the scan is read in the background, and a new board updates the dialog.</summary>
    public async Task RefreshOpenedAsync()
    {
        if (await session.RefreshCardAsync(cardRef, full: false) is { } failed)
            notice(failed);
    }

    /// <summary>The user put this card on a built-in aircraft, so they can take it off again.</summary>
    public bool CanUnlink => card.LinkedBuiltIn is not null;

    private async Task ToggleAsync() => await SendAsync(() => session.SwitchCardAsync(cardRef));

    private async Task SwitchPackageAsync(PackageRowViewModel? row)
    {
        if (row is not null)
            await SendAsync(() => session.SwitchPackageAsync(cardRef, row.Key.Name));
    }

    private async Task RemoveAsync(PackageRowViewModel? row)
    {
        if (row is not null)
            await SendAsync(() => session.RemoveAsync(cardRef, row.Key));
    }

    private async Task SplitAsync(PackageRowViewModel? row)
    {
        if (row is not null)
            await SendAsync(() => session.SplitAsync(cardRef, row.Key));
    }

    private async Task UseCopyAsync(PackageRowViewModel? row)
    {
        if (row?.CopyPath is { } path)
            await SendAsync(() => session.UseCopyAsync(cardRef, row.Key.Name, path));
    }

    private void Search()
    {
        if (Gsx.SearchLink is not { } link)
            return;
        try
        {
            services.OpenLink(link);
        }
        catch (Exception)
        {
            // An exception that escapes a command closes the app; a link the browser cannot open is not worth that.
        }
    }

    /// <summary>Clears the notice, sends one change and shows its refusal.</summary>
    private async Task SendAsync(Func<Task<string?>> change)
    {
        changeStarting();
        if (await change() is { } refused)
            notice(refused);
        // The board this change published may still be queued; snapping to the card held here makes the switch flicker.
        if (session.Current.Board is not { } latest || !Update(latest))
        {
            // New row objects, so a refused Package switch snaps back.
            for (var i = 0; i < Rows.Count; i++)
                Rows[i] = Rows[i].Copy();
            Refresh();
        }
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(SwitchOn));
        OnPropertyChanged(nameof(HasSwitch));
        OnPropertyChanged(nameof(CanSplit));
        OnPropertyChanged(nameof(CanUnlink));
        OnPropertyChanged(nameof(OnlyOneCanBeOn));
        OnPropertyChanged(nameof(ShowCodes));
        OnPropertyChanged(nameof(CodeChips));
        RemoveCommand.NotifyCanExecuteChanged();
        SplitCommand.NotifyCanExecuteChanged();
        UseCopyCommand.NotifyCanExecuteChanged();
    }
}

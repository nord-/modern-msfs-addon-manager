using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Gsx;
using CommunityToolkit.Mvvm.Input;

namespace AddonManager.App.ViewModels;

/// <summary>
/// The read-only dialog of a Marketplace airport that has no card. It offers what the card dialog's package and GSX parts bind
/// to, so both use the same views. Nothing is stored.
/// </summary>
public sealed class AirportDialogViewModel
{
    public AirportDialogViewModel(AirportRing ring, DialogServices services, bool showGsx = true)
    {
        Code = ring.Code;
        Name = ring.Name;
        BuiltIns = [.. ring.Marketplace.Select(BuiltInRow.Of)];
        // A dashed ring is one whose profile is known to be missing; without a GSX folder nothing is known.
        Gsx = showGsx
            ? new GsxSectionViewModel(ring.Dashed ? [new GsxNoProfileRow(ring.Code)] : [], GsxStatus.SearchLink(ring.Code))
            : GsxSectionViewModel.Hidden;
        SearchCommand = new RelayCommand(() =>
        {
            try
            {
                services.OpenLink(Gsx.SearchLink!);
            }
            catch (Exception)
            {
                // As in the card dialog: a link the browser cannot open must not close the app.
            }
        });
    }

    public AirportCode Code { get; }

    public string? Name { get; }

    public IReadOnlyList<PackageRowViewModel> Rows { get; } = [];

    public IReadOnlyList<BuiltInRow> BuiltIns { get; }

    public bool OnlyOneCanBeOn => false;

    public bool CanSplit => false;

    public GsxSectionViewModel Gsx { get; }

    public IRelayCommand SearchCommand { get; }
}

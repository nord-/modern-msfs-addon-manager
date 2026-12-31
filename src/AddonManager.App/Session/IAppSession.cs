using AddonManager.Core.Community;
using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Sim2020;

namespace AddonManager.App.Session;

/// <summary>The window's view of the app session. <see cref="Changed"/> is raised on whatever thread finished the work, never under the session lock.</summary>
public interface IAppSession
{
    SessionView Current { get; }

    event Action<SessionView>? Changed;

    UserState State { get; }

    SimPaths? Paths { get; }

    string DatabaseFile { get; }

    bool TryUsePackagesRoot(string root, out string? refusal);

    Task CompleteFirstRunAsync(IReadOnlyList<LibraryRoot> libraries);

    /// <summary>F5: runs a scan, or joins the run in progress. The view says <see cref="SessionView.IsScanning"/> until the run completes.</summary>
    Task RescanAsync(bool full);

    /// <summary>
    /// Deletes the damaged user data file of a Failed view and starts again, at first run. Does nothing without one; a file that cannot be
    /// deleted shows the error and keeps the offer.
    /// </summary>
    Task DeleteDamagedFileAsync();

    /// <summary>
    /// Why <paramref name="folder"/> can't be a Library, or <c>null</c> when it can: whether the folder can be read. Can block for a long
    /// time on a share that is down, so call it off the UI thread. <c>null</c> before the install is known.
    /// </summary>
    string? LibraryRefusal(string folder);

    /// <summary>
    /// Adds a Library folder after the first run: the list is saved at once and a run follows. Returns the
    /// message to show (a refusal or a failed save), or <c>null</c> when it was saved or nothing changed. Outside the Ready phase it does nothing and returns <c>null</c>.
    /// </summary>
    Task<string?> AddLibraryAsync(string path);

    /// <summary>Removes a folder from the list; same contract as <see cref="AddLibraryAsync"/>. Nothing on disk changes.</summary>
    Task<string?> RemoveLibraryAsync(string path);

    /// <summary>
    /// Turns everything about GSX on or off (#36) and rebuilds the wall without a scan; also while MSFS runs, since nothing on disk changes.
    /// Returns the message of a failed save, or <c>null</c>. Outside the Ready phase it does nothing.
    /// </summary>
    Task<string?> ShowGsxAsync(bool show);

    /// <summary>
    /// Saves the SimBrief name, trimmed; a blank one removes it (#45). Also while MSFS runs. Returns the message of a failed save, or
    /// <c>null</c>. Outside the Ready phase it does nothing.
    /// </summary>
    Task<string?> SetSimBriefNameAsync(string? name);

    /// <summary>
    /// Saves the filters of a menu section (#66), also while MSFS runs and during a scan; the board stays as it is. Returns the message of a
    /// failed save, or <c>null</c>.
    /// </summary>
    Task<string?> SetFiltersAsync(Category section, IReadOnlyList<string> filters);

    /// <summary>Saves whether the wall shows the built-in airports without an add-on or profile (#76), as <see cref="SetFiltersAsync"/> does.</summary>
    Task<string?> ShowBuiltInAirportsAsync(bool show);

    /// <summary>
    /// Turns every switchable Package of the cards on or off in one change (#45, #67); a card that is gone is skipped. Returns the message to
    /// show, or <c>null</c>.
    /// </summary>
    Task<string?> SetCardsAsync(IReadOnlyList<CardRef> cards, bool on);

    /// <summary>
    /// Copies dropped GSX profiles, loose or in a zip, to the GSX folder, over files of the same name, and shows them on their cards without a
    /// scan (#49). Returns the refusal or what was left out, or <c>null</c>. Outside the Ready phase it does nothing.
    /// </summary>
    Task<string?> ImportGsxAsync(IReadOnlyList<string> files);

    /// <summary>
    /// Turns the GSX profile file at <paramref name="path"/> on or off (#53) and shows it on its cards without a scan. Refused while MSFS
    /// runs. Returns the refusal, or <c>null</c>.
    /// </summary>
    Task<string?> SetGsxProfileAsync(string path, bool on);

    /// <summary>The folders outside <paramref name="libraries"/> that Community links into, read now; empty when Community cannot be read.</summary>
    IReadOnlyList<LinkedFolder> LinkedFolders(IReadOnlyList<string> libraries);

    /// <summary>Completes when no change of the links in Community or of the GSX folder is under way.</summary>
    Task ChangesDoneAsync();

    /// <summary>Whether MSFS runs right now; false before the install is known.</summary>
    bool IsSimRunning { get; }

    /// <summary>
    /// The card's switch: sets every switchable Package of the card to the opposite of the switch position, and the wall shows it at once.
    /// Returns the message to show, or <c>null</c> on success (also when the click changes nothing); nothing is thrown.
    /// </summary>
    Task<string?> SwitchCardAsync(CardRef card);

    /// <summary>One Package's switch in the card dialog: turns it on or off without touching the card's other Packages. Returns the message to show, or <c>null</c>.</summary>
    Task<string?> SwitchPackageAsync(CardRef card, PackageName package);

    /// <summary>Removes a Not found Package (and the card it leaves empty) from the app's data. Returns the message to show, or <c>null</c> on success.</summary>
    Task<string?> RemoveAsync(CardRef card, PackageKey package);

    /// <summary>
    /// Reads the card's add-ons and the GSX folder again without a scan (#47), also while MSFS runs: with <paramref name="full"/> everything,
    /// else what changed, and then a card with no change publishes nothing. New add-ons are only found by a scan. Returns the message to show, or <c>null</c>.
    /// </summary>
    Task<string?> RefreshCardAsync(CardRef card, bool full);

    /// <summary>Points the Package's link at another of its copies; a Package that is off stays off.</summary>
    Task<string?> UseCopyAsync(CardRef card, PackageName package, string copyPath);

    /// <summary>The Airports of the latest board's analysis, for ICAO code suggestions; empty before the first board. Never waits on a run.</summary>
    IReadOnlyDictionary<AirportCode, Airport> Airports { get; }

    // The card edits below run off the UI thread, throw nothing and return the message to show, or null on success. A card that is gone
    // from the board gives AppSession.CardGoneText; a locked user-data file gives its usual message.

    /// <summary>Sets the user's name of the card; an empty name brings the computed name back.</summary>
    Task<string?> RenameAsync(CardRef card, string? name);

    /// <summary>Sets the user's image of the card (a copy in the app's data folder is kept, so the file may be moved or deleted); <c>null</c> brings the automatic image back.</summary>
    Task<string?> SetImageAsync(CardRef card, string? path);

    /// <summary>Adds an ICAO code to a Scenery card. The outcome says whether it was added, invalid or taken (and by which card); it is <c>null</c> when the edit did not run.</summary>
    Task<(CodeOutcome? Outcome, string? Message)> AddCodeAsync(CardRef card, string text);

    /// <summary>Removes an ICAO code from a Scenery card and remembers the removal.</summary>
    Task<string?> RemoveCodeAsync(CardRef card, AirportCode code);

    /// <summary>Adds a tag to the card (#50); a blank one does nothing.</summary>
    Task<string?> AddTagAsync(CardRef card, string tag);

    /// <summary>Removes a tag from the card, also one that comes from its folders, and remembers the removal.</summary>
    Task<string?> RemoveTagAsync(CardRef card, string tag);

    /// <summary>Removes a tag from every card (#69), also while MSFS runs; a tag that comes from folders stays away from the cards there are now.</summary>
    Task<string?> RemoveTagEverywhereAsync(string tag);

    /// <summary>Splits one Package off onto a new card of its own; also while MSFS runs, since no link changes.</summary>
    Task<string?> SplitAsync(CardRef card, PackageKey package);

    /// <summary>Moves the Packages of <paramref name="dragged"/> onto <paramref name="target"/> and removes the emptied card.</summary>
    Task<string?> MergeAsync(CardRef dragged, CardRef target);

    /// <summary>Takes a card the user put on a built-in aircraft (#74) off it again.</summary>
    Task<string?> UnlinkBuiltInAsync(CardRef card);

    /// <summary>Moves the card to a menu section; one entering Scenery is merged into the card that has its ICAO codes.</summary>
    Task<string?> MoveToSectionAsync(CardRef card, Category section);
}

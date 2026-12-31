using AddonManager.Core.Cards;
using AddonManager.Core.Content;
using AddonManager.Core.Linking;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using AddonManager.Infrastructure;

namespace AddonManager.App.Session;

public sealed partial class AppSession
{
    /// <summary>What an edit of a card returns when the card is no longer on the board.</summary>
    public const string CardGoneText = "The card is no longer there.";

    public Task<string?> SwitchCardAsync(CardRef card) => Task.Run(() => Change(links =>
    {
        // The card the user clicked: the shown board, which may still list a copy that is gone (D2b).
        if (view.Board is not { } shown || card.In(shown) is not { } found)
            return null;

        var plan = CardSwitch.Toggle(found);
        return plan.Choices.Count == 0 ? null : links.Applier.SetChoices(latestInput!.Index, plan.Choices);
    }));

    public Task<string?> SwitchPackageAsync(CardRef card, PackageName package) => Task.Run(() => Change(links =>
        view.Board is { } shown && card.In(shown)?.Packages.FirstOrDefault(p => p.Kind == PackageKind.Folder && p.Name == package && p.CanSwitch) is { } found
            ? links.Applier.SetChoices(latestInput!.Index, new Dictionary<PackageName, bool> { [package] = !found.On })
            : null));

    public Task<string?> UseCopyAsync(CardRef card, PackageName package, string copyPath) => Task.Run(() => Change(links =>
        view.Board is { } shown && card.In(shown) is not null ? links.Applier.UseCopy(latestInput!.Index, package, copyPath) : null));

    public Task<string?> SetCardsAsync(IReadOnlyList<CardRef> cards, bool on) => Task.Run(() => Change(links =>
    {
        if (view.Board is not { } shown)
            return null;

        var choices = cards.Select(c => c.In(shown)).OfType<Card>()
            .SelectMany(c => CardSwitch.All(c, on).Choices)
            .DistinctBy(c => c.Key)
            .ToDictionary(c => c.Key, c => c.Value);
        return choices.Count == 0 ? null : links.Applier.SetChoices(latestInput!.Index, choices);
    }));

    public Task<string?> SetFiltersAsync(Category section, IReadOnlyList<string> filters)
        => SaveSettingAsync(s => s.Filters, (s, all) => s.Filters = all, before => new Dictionary<Category, IReadOnlyList<string>>(before) { [section] = filters });

    public Task<string?> ShowBuiltInAirportsAsync(bool show)
        => SaveSettingAsync(s => s.ShowBuiltInAirports, (s, value) => s.ShowBuiltInAirports = value, _ => show);

    /// <summary>Saves a setting that changes only what the wall shows, so no board is published; a failed save puts the old value back.</summary>
    private Task<string?> SaveSettingAsync<T>(Func<UserState, T> get, Action<UserState, T> set, Func<T, T> next) => Task.Run(() =>
    {
        lock (gate)
        {
            if (disposed || services is null)
                return null;

            var before = get(State);
            try
            {
                using var scope = services.Store.BeginChange();
                set(State, next(before));
                services.Store.Save(State);
                return null;
            }
            catch (UserDataException e)
            {
                set(State, before);
                return e.Message;
            }
        }
    });

    public Task<string?> RemoveAsync(CardRef card, PackageKey package) => Task.Run(() => Change(links =>
    {
        links.Remover.Remove(State, BuildBoard(latestInput!), latestInput!.Index, package);
        return null;
    }));

    public Task<string?> RenameAsync(CardRef card, string? name)
        => Task.Run(() => EditLook(card, (links, _, id) => links.Editor.Rename(State, id, name)));

    public Task<string?> SetImageAsync(CardRef card, string? path)
        => Task.Run(() => EditLook(card, (links, _, id) => links.Editor.SetImage(State, id, path is null ? null : CardImages.Keep(ImagesFolder, path))));

    /// <summary>Beside the database file, so --data-dir covers it.</summary>
    private string ImagesFolder => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(DatabaseFile))!, "images");

    public Task<(CodeOutcome? Outcome, string? Message)> AddCodeAsync(CardRef card, string text)
        => Task.Run(() => Edit([card], (links, board, ids) => links.Editor.AddCode(State, board, ids[0], text)));

    public Task<string?> RemoveCodeAsync(CardRef card, AirportCode code)
        => Task.Run(() => Edit([card], (links, board, ids) => links.Editor.RemoveCode(State, ids[0], code)));

    public Task<string?> AddTagAsync(CardRef card, string tag)
        => Task.Run(() => EditLook(card, (links, _, id) => links.Editor.AddTag(State, id, tag)));

    public Task<string?> RemoveTagAsync(CardRef card, string tag)
        => Task.Run(() => EditLook(card, (links, board, id) => links.Editor.RemoveTag(State, board, id, tag)));

    public Task<string?> RemoveTagEverywhereAsync(string tag) => Task.Run(() => Change(links =>
    {
        if (view.Board is { } shown)
            links.Editor.RemoveTagEverywhere(State, shown, tag);
        return null;
    }));

    public Task<string?> SplitAsync(CardRef card, PackageKey package)
        => Task.Run(() => Edit([card], (links, _, ids) => links.Editor.Split(State, ids[0], package)).Message);

    public Task<string?> MergeAsync(CardRef dragged, CardRef target)
        => Task.Run(() => Edit([dragged], (links, board, ids) =>
        {
            // The card of a built-in aircraft or airport is not stored: the dragged card is put on that one instead.
            if (target.In(board) is { IsStored: false } builtIn)
                links.Editor.LinkBuiltIn(State, ids[0], builtIn);
            else
                links.Editor.Merge(State, ids[0], StoredId(target, board));
        }));

    public Task<string?> UnlinkBuiltInAsync(CardRef card)
        => Task.Run(() => Edit([card], (links, board, ids) => links.Editor.UnlinkBuiltIn(State, board, ids[0])));

    public Task<string?> MoveToSectionAsync(CardRef card, Category section)
        => Task.Run(() => Edit([card], (links, _, ids) => links.Editor.MoveToSection(State, Reanalyzed(latestInput!), ids[0], section)));

    /// <summary>
    /// Runs one user change under the lock and publishes the board it leaves, from the latest input with Community read now (D3). Returns the
    /// change's value and the message to show (or <c>null</c>); nothing escapes.
    /// </summary>
    private (T? Value, string? Message) Change<T>(Func<AppLinks, (T Value, ApplyResult? Applied)> change, string? notRunMessage = null)
    {
        SessionView? raise;
        T value;
        string? message = null;
        lock (gate)
        {
            // A change that arrives while a run is in progress or after a failed start does nothing (the wall is not Ready).
            if (disposed || !IsReady || services?.Links is not { } links || latestInput is null)
                return (default, notRunMessage);

            ApplyResult? result;
            try
            {
                (value, result) = change(links);
            }
            catch (SimRunningException e)
            {
                return (default, e.Message);
            }
            catch (UserDataException e)
            {
                unsaved = true;
                return (default, e.Message);
            }
            catch (ArgumentException e)
            {
                return (default, e.ParamName is null ? e.Message : e.Message.Replace($" (Parameter '{e.ParamName}')", ""));
            }
            catch (Exception e) when (e is InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                return (default, e.Message);
            }

            if (result is not null)
                message = DescribeUnchanged(result);

            // The error line belongs to the last discovery or run (it recomputes it), so a card change leaves it as it is.
            raise = Publish(view.Board is null ? view : view with { Board = BuildBoard(latestInput) });
        }

        Raise(raise);
        return (value, message);
    }

    private string? Change(Func<AppLinks, ApplyResult?> change) => Change(links => (true, change(links))).Message;

    /// <summary>
    /// Runs a card edit through <see cref="Change{T}"/> on the stored cards the references name on the shown board; a reference to a card that
    /// is gone refuses the edit with <see cref="CardGoneText"/> before anything is called; so does an edit that
    /// cannot run at all (a disposed session, none discovered yet, or a session that is not Ready), so a caller never takes it for saved.
    /// </summary>
    private (T? Value, string? Message) Edit<T>(IReadOnlyList<CardRef> cards, Func<AppLinks, Board, long[], T> edit)
        => Change(links =>
        {
            if (view.Board is not { } shown)
                throw new CardGoneException();

            return (edit(links, shown, [.. cards.Select(c => StoredId(c, shown))]), (ApplyResult?)null);
        }, CardGoneText);

    /// <summary>A card the shown board lists but the state no longer has is as gone as one the board does not list.</summary>
    private long StoredId(CardRef card, Board shown)
        => card.In(shown)?.Id is { } id && State.FindCard(id) is not null ? id : throw new CardGoneException();

    private string? Edit(IReadOnlyList<CardRef> cards, Action<AppLinks, Board, long[]> edit)
        => Edit(cards, (links, board, ids) =>
        {
            edit(links, board, ids);
            return true;
        }).Message;

    /// <summary>An edit of a card's name, image or tags, which the card of a built-in aircraft or airport takes too (#76).</summary>
    private string? EditLook(CardRef card, Action<AppLinks, Board, long> edit)
        => Edit([], (links, board, _) =>
        {
            var id = card.In(board) is { IsStored: false } builtIn
                ? links.Editor.CustomizeBuiltIn(State, builtIn)
                : StoredId(card, board);
            try
            {
                edit(links, board, id);
            }
            finally
            {
                // A refused edit, or one that took the last choice away, leaves nothing to keep for the built-in one.
                State.RemoveEmptyCards();
            }
        });

    /// <summary>What a change left undone, counting the failures and the folders that are gone together; <c>null</c> when nothing.</summary>
    private static string? DescribeUnchanged(ApplyResult result)
    {
        var gone = result.Rejected.Where(r => r.Reason == RejectReason.TargetGone)
            .Select(r => (r.Package, Error: "its folder is gone")).ToList();
        if (result.Failed.Count + gone.Count == 0)
            return null;

        var message = DescribeFailed([.. result.Failed, .. gone]);
        return gone.Count == 0 ? message : $"{message.TrimEnd('.')}. Press F5 to rescan.";
    }

    private static string DescribeFailed(IReadOnlyList<(PackageName Package, string Error)> failed)
        => failed.Count == 1
            ? $"Could not change {failed[0].Package.Value}: {failed[0].Error}"
            : $"{failed.Count} packages could not be changed: {failed[0].Error}";

    private sealed class CardGoneException() : InvalidOperationException(CardGoneText);
}

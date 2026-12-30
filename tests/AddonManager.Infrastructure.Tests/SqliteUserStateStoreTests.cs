using AddonManager.Core.Cards;
using AddonManager.Core.Linking;
using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using Microsoft.Data.Sqlite;

namespace AddonManager.Infrastructure.Tests;

public sealed class SqliteUserStateStoreTests : IDisposable
{
    private readonly TempFolder temp = new();
    private readonly UserDataDatabase db;
    private readonly SqliteUserStateStore store;

    public SqliteUserStateStoreTests()
    {
        db = UserDataDatabase.Open(DbFile);
        store = new SqliteUserStateStore(db);
    }

    private string DbFile => Path.Combine(temp.Root, "userdata.db");

    public void Dispose()
    {
        db.Dispose();
        temp.Dispose();
    }

    private static AirportCode Code(string text)
    {
        Assert.True(AirportCode.TryParse(text, out var code));
        return code;
    }

    private static PackageMemo Memo() => new(
        @"C:\Sim\Addons\acme-esgg", PackageSource.Library, "Gothenburg", "SCENERY", "1.2", @"ContentInfo\t.jpg",
        [Code("ESGG")], [new AirportRecord(Code("ESGG"), "Landvetter", new GeoPoint(57.66, 12.28))])
    {
        TypeDesignators = ["C152"],
        Aircraft = new(AircraftPlaceKind.Container, "Cessna"),
    };

    private void Raw(string sql)
        => db.Write(WriteScope.User, (c, t) =>
        {
            using var cmd = c.CreateCommand();
            cmd.Transaction = t;
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
            return 0;
        });

    private long Count(string table)
        => db.Read(c =>
        {
            using var cmd = c.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM {table}";
            return (long)cmd.ExecuteScalar()!;
        });

    private static CardRecord Card(long id, Category section = Category.Scenery) => new() { Id = id, Created = new DateTimeOffset(2026, 10, 1, 12, 0, 0, TimeSpan.FromHours(2)), Section = section };

    [Fact]
    public void An_empty_file_loads_as_first_run()
    {
        var state = store.Load();

        Assert.Empty(state.Libraries);
        Assert.Empty(state.Cards);
        Assert.Equal(1, state.NextCardId);
        Assert.Null(state.PackagesRoot);
        Assert.True(state.ShowGsx);
        Assert.Null(state.SimBriefName);
        Assert.Empty(state.Filters);
    }

    [Fact]
    public void Everything_survives_a_round_trip()
    {
        var state = new UserState
        {
            Libraries = [new LibraryRoot(@"C:\Sim\B"), new LibraryRoot(@"C:\Sim\A")],
            NextCardId = 9,
            PackagesRoot = @"C:\Packages",
            ShowGsx = false,
            SimBriefName = "some-pilot",
            Filters = new Dictionary<Category, IReadOnlyList<string>> { [Category.Scenery] = ["sweden", "orbx"], [Category.Other] = [] },
        };
        var card = Card(4);
        card.Codes = [Code("EGLL"), Code("ESGG")];
        card.Name = "Gothenburg";
        card.ImagePath = @"C:\img.png";
        card.AddTag("favourite");
        card.RemoveTag("scenery", fromFolder: true);
        state.Cards.Add(card);
        state.Cards.Add(Card(5, Category.Aircraft));
        state.Cards[^1].BuiltIn = "asobo-aircraft-c152";
        state.Packages[new("Acme")] = new PackageState { CardId = 4, Memo = Memo() };
        state.Packages[new("Off")] = new PackageState();
        state.Profiles[new("LPMA-x.ini")] = new PackageState { CardId = 5, Memo = Memo() };

        store.Save(state);
        var loaded = store.Load();

        Assert.Equal(["C:\\Sim\\B", "C:\\Sim\\A"], loaded.Libraries.Select(l => l.Path));
        Assert.Equal(9, loaded.NextCardId);
        Assert.Equal(@"C:\Packages", loaded.PackagesRoot);
        Assert.False(loaded.ShowGsx);
        Assert.Equal("some-pilot", loaded.SimBriefName);
        Assert.Equal(["sweden", "orbx"], loaded.Filters[Category.Scenery]);
        var c = loaded.FindCard(4)!;
        Assert.Equal(["EGLL", "ESGG"], c.Codes.Select(x => x.Value));
        Assert.Equal("Gothenburg", c.Name);
        Assert.Equal(@"C:\img.png", c.ImagePath);
        Assert.Equal(card.Created, c.Created);
        Assert.Equal(["favourite"], c.AddedTags);
        Assert.Equal(["scenery"], c.RemovedTags);
        var p = loaded.Packages[new("acme")];
        Assert.Equal(4, p.CardId);
        Assert.True(Memo().SameAs(p.Memo));
        Assert.Equal(Category.Aircraft, loaded.FindCard(5)!.Section);
        Assert.Equal("asobo-aircraft-c152", loaded.FindCard(5)!.BuiltIn);
        var profile = loaded.Profiles[new("lpma-x.ini")];
        Assert.Equal(5, profile.CardId);
        Assert.True(Memo().SameAs(profile.Memo));
        Assert.Null(loaded.Packages[new("Off")].CardId);
    }

    [Fact]
    public void Card_references_hold_after_a_merge_and_save()
    {
        var state = new UserState();
        var a = state.NewCard(Category.Scenery, [Code("ESGG")], DateTimeOffset.UtcNow);
        var b = state.NewCard(Category.Scenery, [Code("ESGP")], DateTimeOffset.UtcNow);
        state.SetCard(PackageKey.Folder(new("one")), a.Id);
        state.SetCard(PackageKey.Folder(new("two")), b.Id);
        store.Save(state);

        var loaded = store.Load();
        loaded.SetCard(PackageKey.Folder(new("two")), a.Id);
        loaded.RemoveEmptyCards();
        store.Save(loaded);
        var again = store.Load();

        Assert.Equal([a.Id], again.Cards.Select(c => c.Id));
        Assert.Equal(a.Id, again.Packages[new("two")].CardId);
        Assert.Equal(3, again.NextCardId);
    }

    [Fact]
    public void A_card_left_without_packages_is_dropped_on_load()
    {
        var state = new UserState { NextCardId = 3 };
        state.Cards.Add(Card(1));
        state.Cards.Add(Card(2));
        state.Packages[new("p")] = new PackageState { CardId = 1 };

        store.Save(state);
        var loaded = store.Load();

        Assert.Equal([1L], loaded.Cards.Select(c => c.Id));
        Assert.Equal(3, loaded.NextCardId);
    }

    [Fact]
    public void A_folder_package_and_a_profile_with_one_name_are_both_stored()
    {
        var state = new UserState { NextCardId = 3 };
        state.Cards.Add(Card(1));
        state.Cards.Add(Card(2));
        state.Packages[new("LPMA")] = new PackageState { CardId = 1 };
        state.Profiles[new("lpma")] = new PackageState { CardId = 2 };

        store.Save(state);
        var loaded = store.Load();

        Assert.Equal(1, loaded.Packages[new("LPMA")].CardId);
        Assert.Equal(2, loaded.Profiles[new("LPMA")].CardId);
        Assert.Equal(2, Count("package"));
    }

    [Fact]
    public void Package_names_differing_only_in_case_are_one_package()
    {
        var state = new UserState();
        state.Packages[new("Foo")] = new PackageState();
        state.Packages[new("FOO")] = new PackageState { Memo = Memo() };

        store.Save(state);

        Assert.Equal(1, Count("package"));
        Assert.NotNull(store.Load().Packages[new("foo")].Memo);
    }

    // Every file the released app wrote has version 2 or lower, without the table of the tags.
    [Fact]
    public void A_new_schema_version_leaves_the_user_tables_untouched_and_adds_the_tags()
    {
        var state = new UserState { Libraries = [new LibraryRoot(@"C:\L")] };
        state.Cards.Add(Card(4));
        state.Packages[new("p")] = new PackageState { CardId = 4, Memo = Memo() };
        store.Save(state);
        db.Dispose();
        using (var raw = new SqliteConnection($"Data Source={DbFile};Pooling=False"))
        {
            raw.Open();
            using var cmd = raw.CreateCommand();
            cmd.CommandText = "DROP TABLE card_tag; PRAGMA user_version = 2";
            cmd.ExecuteNonQuery();
        }

        using var reopened = UserDataDatabase.Open(DbFile);
        var again = new SqliteUserStateStore(reopened);
        var loaded = again.Load();

        Assert.Single(loaded.Libraries);
        Assert.NotNull(loaded.Packages[new("p")].Memo);
        loaded.FindCard(4)!.AddTag("new");
        again.Save(loaded);
        Assert.Equal(["new"], again.Load().FindCard(4)!.AddedTags);
    }

    [Fact]
    public void Saving_through_cache_only_access_is_refused()
    {
        db.Dispose();
        using var cacheOnly = UserDataDatabase.Open(DbFile, UserDataAccess.CacheOnly);
        var cacheStore = new SqliteUserStateStore(cacheOnly);

        Assert.Empty(cacheStore.Load().Libraries);
        Assert.Throws<InvalidOperationException>(() => cacheStore.Save(new UserState()));
    }

    [Theory]
    [InlineData("INSERT INTO card(id, section, created) VALUES (1, 'Bogus', '2026-10-01T12:00:00.0000000+00:00')")]
    [InlineData("INSERT INTO package(kind, name_key, name, memo) VALUES ('Folder', 'P', 'p', '{ broken')")]
    [InlineData("INSERT INTO package(kind, name_key, name) VALUES ('Weird', 'P', 'p')")]
    public void A_user_row_that_cannot_be_read_stops_the_load_naming_the_file(string sql)
    {
        Raw(sql);

        var ex = Assert.Throws<UserDataException>(() => store.Load());

        Assert.Equal(Path.GetFullPath(DbFile), ex.FilePath);
        Assert.True(ex.IsDamaged);
    }

    private string StoredMemo()
    {
        var state = new UserState();
        state.Packages[new("Acme")] = new PackageState { Memo = Memo() };
        store.Save(state);
        return db.Read(c =>
        {
            using var cmd = c.CreateCommand();
            cmd.CommandText = "SELECT memo FROM package";
            return (string)cmd.ExecuteScalar()!;
        });
    }

    [Fact]
    public void A_stored_memo_holds_enum_names()
    {
        var memo = StoredMemo();

        Assert.Contains("\"Library\"", memo);
        Assert.Contains("\"Container\"", memo);
    }

    [Theory]
    [InlineData("\"Source\":\"Library\"", "\"Source\":\"Bogus\"")]
    [InlineData("\"Source\":\"Library\"", "\"Source\":0")]
    [InlineData("\"Source\":\"Library\"", "\"Source\":9")]
    public void A_memo_enum_that_is_unknown_or_an_integer_stops_the_load(string from, string to)
    {
        var memo = StoredMemo();
        Assert.Contains(from, memo);
        Raw($"UPDATE package SET memo = '{memo.Replace(from, to)}'");

        Assert.True(Assert.Throws<UserDataException>(() => store.Load()).IsDamaged);
    }

    [Fact]
    public void A_missing_user_table_stops_the_load_naming_the_file()
    {
        Raw("DROP TABLE package");

        var ex = Assert.Throws<UserDataException>(() => store.Load());

        Assert.Equal(Path.GetFullPath(DbFile), ex.FilePath);
        Assert.Contains("cannot be used", ex.Message);
    }

    [Fact]
    public void Libraries_round_trip_as_paths_in_order()
    {
        store.Save(new UserState { Libraries = [new LibraryRoot(@"D:\B"), new LibraryRoot(@"D:\A")] });

        Assert.Equal([@"D:\B", @"D:\A"], store.Load().Libraries.Select(l => l.Path));
    }

    [Fact]
    public void Invalid_ICAO_codes_are_dropped_on_load()
    {
        Raw("INSERT INTO card(id, section, created) VALUES (1, 'Scenery', '2026-10-01T12:00:00.0000000+00:00')");
        Raw("INSERT INTO card_code(card_id, code) VALUES (1, 'ESGG'), (1, '??')");
        Raw("INSERT INTO package(kind, name_key, name, card_id) VALUES ('Folder', 'P', 'p', 1)");

        var card = store.Load().FindCard(1)!;

        Assert.Equal(["ESGG"], card.Codes.Select(c => c.Value));
    }

    [Fact]
    public void Codes_of_a_card_outside_scenery_are_kept()
    {
        var state = new UserState { NextCardId = 6 };
        var card = Card(5, Category.Other);
        card.Codes = [Code("EHAM")];
        state.Cards.Add(card);
        state.Packages[new("a")] = new PackageState { CardId = 5 };

        store.Save(state);

        Assert.Equal(["EHAM"], store.Load().FindCard(5)!.Codes.Select(c => c.Value));
    }

    [Fact]
    public void Card_invariants_are_restored_on_load()
    {
        Raw("INSERT INTO card(id, section, created) VALUES (1, 'Scenery', '2026-10-01T12:00:00.0000000+00:00'), (7, 'Aircraft', '2026-10-01T12:00:00.0000000+00:00'), (8, 'Scenery', '2026-10-01T12:00:00.0000000+00:00')");
        Raw("INSERT INTO card_code(card_id, code) VALUES (1, 'ESGP'), (1, 'ESGG'), (7, 'EGLL')");
        Raw("INSERT INTO package(kind, name_key, name, card_id) VALUES ('Folder', 'A', 'a', 1), ('Folder', 'B', 'b', 7)");
        Raw("INSERT INTO setting(key, value) VALUES ('next_card_id', '3')");

        var loaded = store.Load();

        var one = loaded.FindCard(1)!;
        Assert.Equal(["ESGG", "ESGP"], one.Codes.Select(c => c.Value));
        Assert.Equal(["EGLL"], loaded.FindCard(7)!.Codes.Select(c => c.Value));
        Assert.Null(loaded.FindCard(8));
        Assert.Equal(9, loaded.NextCardId);
    }

    [Fact]
    public void A_missing_next_card_id_is_set_above_every_card_id_ever_stored()
    {
        Raw("INSERT INTO card(id, section, created) VALUES (5, 'Scenery', '2026-10-01T12:00:00.0000000+00:00')");
        Raw("INSERT INTO package(kind, name_key, name, card_id) VALUES ('Folder', 'A', 'a', 5)");

        Assert.Equal(6, store.Load().NextCardId);
    }

    // A second connection, like an SQLite editor; it gives up after one second instead of waiting out the default.
    private SqliteConnection Other()
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DbFile, Mode = SqliteOpenMode.ReadWrite, Pooling = false, DefaultTimeout = 1 }.ToString());
        c.Open();
        return c;
    }

    private static void Exec(SqliteConnection c, string sql)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static long CardsSeenBy(SqliteConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM card";
        return (long)cmd.ExecuteScalar()!;
    }

    private static UserState WithCard()
    {
        var state = new UserState();
        state.NewCard(Category.Scenery, [], DateTimeOffset.UnixEpoch);
        return state;
    }

    [Fact]
    public void A_nested_change_joins_the_outer_one_and_commits_once()
    {
        using var other = Other();

        using (store.BeginChange())
        {
            using (store.BeginChange())
                store.Save(WithCard());

            // The inner dispose commits nothing, and the write lock is still held.
            Assert.Equal(0, CardsSeenBy(other));
            Assert.Throws<SqliteException>(() => Exec(other, "BEGIN IMMEDIATE"));
        }

        Assert.Equal(1, CardsSeenBy(other));
        Exec(other, "BEGIN IMMEDIATE");
        Exec(other, "ROLLBACK");
    }

    [Fact]
    public void A_save_inside_a_change_commits_at_dispose_and_releases_the_lock()
    {
        using var other = Other();
        var change = store.BeginChange();
        store.Save(WithCard());

        Assert.Equal(0, CardsSeenBy(other));
        Assert.Throws<SqliteException>(() => Exec(other, "BEGIN IMMEDIATE"));

        change.Dispose();

        Assert.Equal(1, CardsSeenBy(other));
        Exec(other, "BEGIN IMMEDIATE");
        Exec(other, "ROLLBACK");
    }

    [Fact]
    public void A_change_disposed_without_a_save_writes_nothing()
    {
        store.Save(WithCard());
        using var other = Other();

        using (store.BeginChange())
        {
        }

        Assert.Equal(1, CardsSeenBy(other));
        Assert.Equal(1, Count("card"));
        Exec(other, "BEGIN IMMEDIATE");
        Exec(other, "ROLLBACK");
    }

    [Fact]
    public void A_load_inside_a_change_on_the_same_thread_sees_the_unsaved_rows()
    {
        store.Save(WithCard());

        using (store.BeginChange())
        {
            store.Save(new UserState());
            Assert.Empty(store.Load().Cards);
        }

        Assert.Empty(store.Load().Cards);
    }

    private void SaveThenThrow()
    {
        using var change = store.BeginChange();
        store.Save(new UserState());
        throw new InvalidOperationException("boom");
    }

    [Fact]
    public void A_change_that_throws_rolls_back_and_releases_the_lock()
    {
        store.Save(WithCard());
        using var other = Other();

        Assert.Throws<InvalidOperationException>(SaveThenThrow);

        // The scope cannot tell why it ends, so it commits the Save; what matters is that the lock is gone.
        Exec(other, "BEGIN IMMEDIATE");
        Exec(other, "ROLLBACK");
    }
}

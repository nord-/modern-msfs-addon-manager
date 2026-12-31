using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using AddonManager.Core.Cards;
using AddonManager.Core.Community;
using AddonManager.Core.Content;
using AddonManager.Core.Packages;
using AddonManager.Core.State;
using Microsoft.Data.Sqlite;

namespace AddonManager.Infrastructure;

/// <summary>
/// Stores <see cref="UserState"/> in the user tables of the shared <see cref="UserDataDatabase"/> (spec 11). <see cref="Save"/> replaces every
/// user row in one transaction. <see cref="Load"/> repairs what a hand edit can break (ICAO codes, card invariants) and throws
/// a damaged <see cref="UserDataException"/> for a row it cannot read, leaving the file untouched.
/// </summary>
public sealed class SqliteUserStateStore(UserDataDatabase db) : IUserStateStore
{
    private const string NextCardIdKey = "next_card_id";
    private const string PackagesRootKey = "packages_root";
    private const string HideGsxKey = "hide_gsx";
    private const string ShowBuiltInAirportsKey = "show_builtin_airports";
    private const string SimBriefNameKey = "simbrief_name";
    private const string FiltersKey = "filters";
    // A setting, not a column: the file keeps its version, so an older build still opens it (and drops these links when it saves).
    private const string BuiltInLinksKey = "builtin_links";

    // The scan cache's options plus enum names: a reordered enum must not change a stored memo, and an unknown name or a number is damage.
    private static readonly JsonSerializerOptions Json = new(ContentJson.Options)
    {
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    public UserState Load()
    {
        try
        {
            return db.Read(Load);
        }
        catch (Exception ex) when (ex is JsonException or FormatException or ArgumentException or InvalidCastException or OverflowException)
        {
            throw Damaged(ex.Message);
        }
    }

    public IDisposable BeginChange() => db.BeginUserChange();

    public void Save(UserState state)
        => db.Write(WriteScope.User, (c, tx) =>
        {
            // Children first: foreign keys are on.
            foreach (var table in new[] { "package", "card_code", "card_tag", "card", "library", "setting" })
                Run(c, tx, $"DELETE FROM {table}");

            InsertLibraries(c, tx, state);
            InsertCards(c, tx, state);
            InsertPackages(c, tx, state);
            InsertSettings(c, tx, state);
            return 0;
        });

    private UserState Load(SqliteConnection c)
    {
        var state = new UserState();
        var settings = Rows(c, "SELECT key, value FROM setting", r => (Key: r.GetString(0), Value: r.GetString(1))).ToDictionary(s => s.Key, s => s.Value);

        foreach (var path in Rows(c, "SELECT path FROM library ORDER BY position", r => r.GetString(0)))
            state.Libraries.Add(new LibraryRoot(path));

        var cards = ReadCards(c);
        var maxId = cards.Count == 0 ? 0 : cards.Max(card => card.Id);
        ReadPackages(c, state);
        state.Cards = cards;
        if (settings.TryGetValue(BuiltInLinksKey, out var json))
        {
            var links = JsonSerializer.Deserialize<Dictionary<long, string>>(json, Json) ?? throw Damaged("The built-in links are empty.");
            foreach (var card in cards)
                card.BuiltIn = links.GetValueOrDefault(card.Id);
        }

        // R2, after the links are known; the dropped cards keep their ids reserved through NextCardId below.
        state.RemoveEmptyCards();

        var onCards = state.Cards.Select(card => card.Id).ToHashSet();
        foreach (var package in state.Packages.Keys.ToList().Where(k => state.Packages[k].CardId is { } id && !onCards.Contains(id)))
            state.Packages[package] = state.Packages[package] with { CardId = null };
        foreach (var package in state.Profiles.Keys.ToList().Where(k => state.Profiles[k].CardId is { } id && !onCards.Contains(id)))
            state.Profiles[package] = state.Profiles[package] with { CardId = null };

        state.PackagesRoot = settings.GetValueOrDefault(PackagesRootKey);
        state.ShowGsx = !settings.ContainsKey(HideGsxKey);
        state.ShowBuiltInAirports = settings.ContainsKey(ShowBuiltInAirportsKey);
        state.SimBriefName = settings.GetValueOrDefault(SimBriefNameKey);
        if (settings.TryGetValue(FiltersKey, out var filters))
            state.Filters = JsonSerializer.Deserialize<Dictionary<Category, IReadOnlyList<string>>>(filters, Json) ?? throw Damaged("The filters are empty.");

        var stored = settings.TryGetValue(NextCardIdKey, out var next) ? long.Parse(next, NumberStyles.None, CultureInfo.InvariantCulture) : 0;
        state.NextCardId = Math.Max(Math.Max(stored, maxId + 1), 1);
        return state;
    }

    private List<CardRecord> ReadCards(SqliteConnection c)
    {
        var cards = new Dictionary<long, CardRecord>();
        foreach (var r in Rows(c, "SELECT id, section, name, image_path, created FROM card ORDER BY id", r => (
            Id: r.GetInt64(0), Section: r.GetString(1), Name: r.IsDBNull(2) ? null : r.GetString(2), Image: r.IsDBNull(3) ? null : r.GetString(3), Created: r.GetString(4))))
        {
            if (!cards.TryAdd(r.Id, new CardRecord
            {
                Id = r.Id,
                Section = ParseEnum<Category>(r.Section, "card"),
                Name = r.Name,
                ImagePath = r.Image,
                Created = DateTimeOffset.Parse(r.Created, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
            }))
            {
                throw Damaged($"The card id {r.Id} is stored twice.");
            }
        }

        foreach (var row in Rows(c, "SELECT card_id, code FROM card_code ORDER BY code", r => (CardId: r.GetInt64(0), Code: r.GetString(1))))
        {
            // An invalid ICAO code is dropped (C3).
            if (cards.TryGetValue(row.CardId, out var card) && AirportCode.TryParse(row.Code, out var code))
                card.AddCode(code);
        }

        foreach (var row in Rows(c, "SELECT card_id, tag, added FROM card_tag", r => (CardId: r.GetInt64(0), Tag: r.GetString(1), Added: r.GetBoolean(2))))
        {
            if (cards.TryGetValue(row.CardId, out var card))
                (row.Added ? card.AddedTags : card.RemovedTags).Add(row.Tag);
        }

        return [.. cards.Values];
    }

    private void ReadPackages(SqliteConnection c, UserState state)
    {
        foreach (var r in Rows(c, "SELECT kind, name, card_id, memo FROM package", r => (
            Kind: r.GetString(0), Name: r.GetString(1), CardId: r.IsDBNull(2) ? (long?)null : r.GetInt64(2), Memo: r.IsDBNull(3) ? null : r.GetString(3))))
        {
            var package = new PackageState
            {
                CardId = r.CardId,
                Memo = r.Memo is null ? null : JsonSerializer.Deserialize<PackageMemo>(r.Memo, Json) ?? throw Damaged($"The memo of '{r.Name}' is empty."),
            };
            (ParseEnum<PackageKind>(r.Kind, "package") == PackageKind.Folder ? state.Packages : state.Profiles)[new PackageName(r.Name)] = package;
        }
    }

    private static void InsertLibraries(SqliteConnection c, SqliteTransaction tx, UserState state)
    {
        using var cmd = Command(c, tx, "INSERT INTO library(position, path) VALUES ($position, $path)");
        for (var i = 0; i < state.Libraries.Count; i++)
        {
            Set(cmd, "$position", i);
            Set(cmd, "$path", state.Libraries[i].Path);
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertCards(SqliteConnection c, SqliteTransaction tx, UserState state)
    {
        using var card = Command(c, tx, "INSERT INTO card(id, section, name, image_path, created) VALUES ($id, $section, $name, $image, $created)");
        using var code = Command(c, tx, "INSERT INTO card_code(card_id, code) VALUES ($id, $code)");
        using var tag = Command(c, tx, "INSERT INTO card_tag(card_id, tag, added) VALUES ($id, $tag, $added)");
        foreach (var record in state.Cards)
        {
            Set(card, "$id", record.Id);
            Set(card, "$section", record.Section.ToString());
            Set(card, "$name", record.Name);
            Set(card, "$image", record.ImagePath);
            Set(card, "$created", record.Created.ToString("O", CultureInfo.InvariantCulture));
            card.ExecuteNonQuery();

            foreach (var value in record.Codes)
            {
                Set(code, "$id", record.Id);
                Set(code, "$code", value.Value);
                code.ExecuteNonQuery();
            }

            foreach (var (value, added) in record.AddedTags.Select(t => (t, true)).Concat(record.RemovedTags.Select(t => (t, false))))
            {
                Set(tag, "$id", record.Id);
                Set(tag, "$tag", value);
                Set(tag, "$added", added);
                tag.ExecuteNonQuery();
            }
        }
    }

    private static void InsertPackages(SqliteConnection c, SqliteTransaction tx, UserState state)
    {
        using var cmd = Command(c, tx, "INSERT INTO package(kind, name_key, name, card_id, memo) VALUES ($kind, $key, $name, $card, $memo)");
        var cardIds = state.Cards.Select(card => card.Id).ToHashSet();
        foreach (var (kind, states) in new[] { (PackageKind.Folder, state.Packages), (PackageKind.GsxProfile, state.Profiles) })
        {
            foreach (var (name, package) in states)
            {
                Set(cmd, "$kind", kind.ToString());
                Set(cmd, "$key", name.Value.ToUpperInvariant());
                Set(cmd, "$name", name.Value);
                // A Package pointing at a card that is not stored would break the foreign key; it is saved without a card.
                Set(cmd, "$card", package.CardId is { } id && cardIds.Contains(id) ? id : null);
                Set(cmd, "$memo", package.Memo is null ? null : JsonSerializer.Serialize(package.Memo, Json));
                cmd.ExecuteNonQuery();
            }
        }
    }

    private static void InsertSettings(SqliteConnection c, SqliteTransaction tx, UserState state)
    {
        using var cmd = Command(c, tx, "INSERT INTO setting(key, value) VALUES ($key, $value)");
        void Put(string key, string? value)
        {
            if (value is null)
                return;
            Set(cmd, "$key", key);
            Set(cmd, "$value", value);
            cmd.ExecuteNonQuery();
        }

        Put(NextCardIdKey, state.NextCardId.ToString(CultureInfo.InvariantCulture));
        Put(PackagesRootKey, state.PackagesRoot);
        Put(HideGsxKey, state.ShowGsx ? null : "1");
        Put(ShowBuiltInAirportsKey, state.ShowBuiltInAirports ? "1" : null);
        Put(SimBriefNameKey, state.SimBriefName);
        Put(FiltersKey, state.Filters.Values.Any(f => f.Count > 0) ? JsonSerializer.Serialize(state.Filters, Json) : null);
        var links = state.Cards.Where(card => card.BuiltIn is not null).ToDictionary(card => card.Id, card => card.BuiltIn!);
        Put(BuiltInLinksKey, links.Count > 0 ? JsonSerializer.Serialize(links, Json) : null);
    }

    private UserDataException Damaged(string detail) => UserDataException.Damaged(db.FilePath, detail);

    private T ParseEnum<T>(string text, string table) where T : struct, Enum
        => Enum.TryParse<T>(text, out var value) && Enum.IsDefined(value) && !int.TryParse(text, out _)
            ? value
            : throw Damaged($"The {table} table holds '{text}', which is not a {typeof(T).Name}.");

    private static List<T> Rows<T>(SqliteConnection c, string sql, Func<SqliteDataReader, T> read)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        using var reader = cmd.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
            rows.Add(read(reader));
        return rows;
    }

    private static SqliteCommand Command(SqliteConnection c, SqliteTransaction tx, string sql)
    {
        var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        return cmd;
    }

    private static void Run(SqliteConnection c, SqliteTransaction tx, string sql)
    {
        using var cmd = Command(c, tx, sql);
        cmd.ExecuteNonQuery();
    }

    private static void Set(SqliteCommand cmd, string name, object? value)
    {
        if (cmd.Parameters.Contains(name))
            cmd.Parameters[name].Value = value ?? DBNull.Value;
        else
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
    }
}

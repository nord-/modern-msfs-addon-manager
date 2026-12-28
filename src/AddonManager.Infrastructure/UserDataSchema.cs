namespace AddonManager.Infrastructure;

/// <summary>The DDL of the single user data file. <c>scan_package</c> is the only cache table; the rest is the user's.</summary>
internal static class UserDataSchema
{
    /// <summary>Cache tables: dropped and recreated whenever the schema version changes.</summary>
    public const string CacheTables = """
        CREATE TABLE scan_package (key TEXT PRIMARY KEY, content TEXT NOT NULL);
        """;

    /// <summary>The tables of <see cref="UserTables"/>, which every version has: a versioned file without them is not ours.</summary>
    public static readonly string[] UserTableNames = ["library", "card", "card_code", "package", "setting"];

    public const string UserTables = """
        CREATE TABLE library (position INTEGER PRIMARY KEY, path TEXT NOT NULL);
        CREATE TABLE card (id INTEGER PRIMARY KEY, section TEXT NOT NULL, name TEXT, image_path TEXT, created TEXT NOT NULL);
        CREATE TABLE card_code (card_id INTEGER NOT NULL REFERENCES card(id) ON DELETE CASCADE, code TEXT NOT NULL, PRIMARY KEY (card_id, code));
        CREATE TABLE package (kind TEXT NOT NULL, name_key TEXT NOT NULL, name TEXT NOT NULL, card_id INTEGER REFERENCES card(id),
                              memo TEXT, PRIMARY KEY (kind, name_key));
        CREATE TABLE setting (key TEXT PRIMARY KEY, value TEXT NOT NULL);
        """;

    /// <summary>New in version 3 (#50), so it is also added to a file of an earlier version. <c>added</c>: 1 for a tag the user added, 0 for a folder tag the user removed.</summary>
    public const string CardTagTable = """
        CREATE TABLE IF NOT EXISTS card_tag (card_id INTEGER NOT NULL REFERENCES card(id) ON DELETE CASCADE, tag TEXT NOT NULL,
                                             added INTEGER NOT NULL, PRIMARY KEY (card_id, tag));
        """;

    public const string DropCacheTables = "DROP TABLE IF EXISTS scan_package;";
}

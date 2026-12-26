using Microsoft.Data.Sqlite;

namespace AddonManager.Infrastructure.Tests;

public sealed class UserDataDatabaseTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private string DbFile => Path.Combine(_temp.Root, "userdata.db");

    public void Dispose() => _temp.Dispose();

    private static string? Scalar(SqliteConnection c, string sql)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToString(cmd.ExecuteScalar());
    }

    private static void Exec(SqliteConnection c, SqliteTransaction? t, string sql)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = t;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static SqliteConnection Raw(string file, SqliteOpenMode mode = SqliteOpenMode.ReadWrite)
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Mode = mode, Pooling = false }.ToString());
        c.Open();
        return c;
    }

    private const int Corrupt = 11;

    private const string OldFile = """
        CREATE TABLE snapshot_entry (name TEXT NOT NULL);
        CREATE TABLE library (position INTEGER PRIMARY KEY, path TEXT NOT NULL, sections TEXT NOT NULL);
        """;

    private static void CreateRaw(string file, string sql)
    {
        using var c = Raw(file, SqliteOpenMode.ReadWriteCreate);
        Exec(c, null, sql);
    }

    private static string[] SetAside(string folder)
        => Directory.GetFiles(folder, "userdata.db.before-rework-*").Where(f => !f.EndsWith("-wal") && !f.EndsWith("-shm")).ToArray();

    private static UserDataException AssertError(string file, bool damaged, string message, Action open)
    {
        var ex = Assert.Throws<UserDataException>(open);
        Assert.Equal(file, ex.FilePath);
        Assert.Equal(damaged, ex.IsDamaged);
        Assert.Contains(message, ex.Message);
        return ex;
    }

    private static string Locked(string file) => $"'{file}' is locked by another program. Close it and try again.";

    [Fact]
    public void Open_creates_a_missing_folder()
    {
        var file = Path.Combine(_temp.Root, "sub", "userdata.db");
        using var db = UserDataDatabase.Open(file);
        Assert.True(File.Exists(file));
    }

    [Fact]
    public void Open_creates_the_schema_with_one_version_in_wal_mode()
    {
        using var db = UserDataDatabase.Open(DbFile);

        Assert.Equal("wal", db.Read(c => Scalar(c, "PRAGMA journal_mode")));
        Assert.Equal(UserDataDatabase.SchemaVersion.ToString(), db.Read(c => Scalar(c, "PRAGMA user_version")));
        Assert.Equal("0", db.Read(c => Scalar(c, "SELECT count(*) FROM sqlite_master WHERE name IN ('meta', 'snapshot_entry')")));
    }

    [Fact]
    public void Another_schema_version_drops_only_the_cache_tables()
    {
        using (var db = UserDataDatabase.Open(DbFile))
        {
            db.Write(WriteScope.User, (c, t) => { Exec(c, t, "INSERT INTO card(id, section, created) VALUES (1, 'Scenery', 'now')"); return 0; });
            db.Write(WriteScope.Cache, (c, t) => { Exec(c, t, "INSERT INTO scan_package(key, content) VALUES ('K', '{}')"); return 0; });
        }

        CreateRaw(DbFile, "PRAGMA user_version = 1");

        using var again = UserDataDatabase.Open(DbFile);
        Assert.Equal("0", again.Read(c => Scalar(c, "SELECT count(*) FROM scan_package")));
        Assert.Equal("1", again.Read(c => Scalar(c, "SELECT count(*) FROM card")));
        Assert.Equal(UserDataDatabase.SchemaVersion.ToString(), again.Read(c => Scalar(c, "PRAGMA user_version")));
    }

    [Fact]
    public void A_file_from_before_the_rework_is_set_aside_and_a_new_one_created()
    {
        CreateRaw(DbFile, OldFile + "INSERT INTO library VALUES (0, 'D:\\Lib', '')");
        var old = File.ReadAllBytes(DbFile);

        using var db = UserDataDatabase.Open(DbFile);

        Assert.Equal("0", db.Read(c => Scalar(c, "SELECT count(*) FROM library")));
        Assert.Equal(old, File.ReadAllBytes(Assert.Single(SetAside(_temp.Root))));
    }

    [Fact]
    public void Rows_only_in_the_log_of_an_old_file_are_kept()
    {
        var source = Path.Combine(_temp.Root, "source.db");
        using var writer = Raw(source, SqliteOpenMode.ReadWriteCreate);
        Exec(writer, null, "PRAGMA journal_mode = WAL");
        Exec(writer, null, "PRAGMA wal_autocheckpoint = 0");
        Exec(writer, null, OldFile);
        Exec(writer, null, "PRAGMA wal_checkpoint(TRUNCATE)");
        Exec(writer, null, "INSERT INTO library VALUES (0, 'D:\\OnlyInTheLog', '')");
        File.Copy(source, DbFile);
        File.Copy(source + "-wal", DbFile + "-wal");

        using (UserDataDatabase.Open(DbFile))
        {
        }

        var alone = Path.Combine(_temp.Root, "alone.db");
        File.Copy(Assert.Single(SetAside(_temp.Root)), alone);
        using var kept = Raw(alone);
        Assert.Equal(@"D:\OnlyInTheLog", Scalar(kept, "SELECT path FROM library"));
    }

    [Fact]
    public void An_old_file_held_open_is_reported_and_stays()
    {
        CreateRaw(DbFile, OldFile);
        var old = File.ReadAllBytes(DbFile);

        using (new FileStream(DbFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            AssertError(DbFile, false, $"'{DbFile}' cannot be used:", () => UserDataDatabase.Open(DbFile));

        Assert.Equal(old, File.ReadAllBytes(DbFile));
        Assert.Empty(SetAside(_temp.Root));
    }

    [Fact]
    public void An_old_file_with_a_reader_on_its_log_is_locked_and_stays()
    {
        CreateRaw(DbFile, "PRAGMA journal_mode = WAL;" + OldFile);
        using var reader = Raw(DbFile);
        Assert.Equal("0", Scalar(reader, "SELECT count(*) FROM library"));
        // A row that stays in the log, since the reader keeps the writer from being the last connection.
        CreateRaw(DbFile, "INSERT INTO library VALUES (0, 'D:\\Lib', '')");
        using var read = reader.BeginTransaction(deferred: true);
        using var count = reader.CreateCommand();
        count.Transaction = read;
        count.CommandText = "SELECT count(*) FROM library";
        count.ExecuteScalar();

        AssertError(DbFile, false, Locked(DbFile), () => UserDataDatabase.Open(DbFile));

        Assert.True(File.Exists(DbFile));
        Assert.Empty(SetAside(_temp.Root));
    }

    [Fact]
    public void Cache_only_access_to_an_old_file_asks_to_run_the_app()
    {
        CreateRaw(DbFile, OldFile);
        var old = File.ReadAllBytes(DbFile);

        AssertError(DbFile, false, $"Run the app once to update '{DbFile}'.", () => UserDataDatabase.Open(DbFile, UserDataAccess.CacheOnly));

        Assert.Equal(old, File.ReadAllBytes(DbFile));
        Assert.Empty(SetAside(_temp.Root));
    }

    [Fact]
    public void A_file_that_is_not_a_database_is_never_written()
    {
        var junk = Enumerable.Repeat((byte)0x5A, 4096).ToArray();
        File.WriteAllBytes(DbFile, junk);

        AssertError(DbFile, true, $"'{DbFile}' is damaged.", () => UserDataDatabase.Open(DbFile));

        Assert.Equal(junk, File.ReadAllBytes(DbFile));
        Assert.Equal([DbFile], Directory.GetFiles(_temp.Root));
    }

    [Theory]
    [InlineData("CREATE TABLE t (a TEXT)")]
    [InlineData("CREATE TABLE meta (a TEXT)")]
    [InlineData("CREATE TABLE scan_package (a TEXT); PRAGMA user_version = 1")]
    [InlineData("CREATE TABLE scan_package (a TEXT); PRAGMA user_version = 2")]
    public void A_foreign_database_is_never_written(string schema)
    {
        CreateRaw(DbFile, schema);
        var before = File.ReadAllBytes(DbFile);

        AssertError(DbFile, true, $"'{DbFile}' is not a user data file.", () => UserDataDatabase.Open(DbFile));

        Assert.Equal(before, File.ReadAllBytes(DbFile));
        Assert.Equal([DbFile], Directory.GetFiles(_temp.Root));
    }

    [Fact]
    public void A_damaged_page_met_by_a_read_names_the_file()
    {
        using var db = UserDataDatabase.Open(DbFile);

        AssertError(DbFile, true, $"'{DbFile}' is damaged.", () => db.Read<int>(_ => throw new SqliteException("x", Corrupt)));
    }

    [Fact]
    public void A_commit_that_fails_names_the_file_and_releases_the_lock()
    {
        using var db = UserDataDatabase.Open(DbFile);
        var scope = db.BeginUserChange();
        db.Write(WriteScope.User, (c, t) =>
        {
            Exec(c, t, "PRAGMA defer_foreign_keys = ON");
            Exec(c, t, "INSERT INTO package(kind, name_key, name, card_id) VALUES ('Folder', 'P', 'p', 99)");
            return 0;
        });

        AssertError(DbFile, false, $"'{DbFile}' cannot be used:", scope.Dispose);

        Assert.Equal(0, db.Write(WriteScope.User, (c, t) => 0));
    }

    [Fact]
    public void A_newer_user_version_stops_with_an_error_naming_the_file_and_writes_nothing()
    {
        using (var db = UserDataDatabase.Open(DbFile))
        {
            db.Write(WriteScope.User, (c, t) => { Exec(c, t, "PRAGMA user_version = 9"); return 0; });
        }

        var before = File.ReadAllBytes(DbFile);
        AssertError(DbFile, false, $"'{DbFile}' was written by a newer version of the app (user data version 9).", () => UserDataDatabase.Open(DbFile));
        Assert.Equal(before, File.ReadAllBytes(DbFile));
    }

    [Fact]
    public void A_newer_version_waiting_in_the_wal_is_refused_without_a_checkpoint()
    {
        using (UserDataDatabase.Open(DbFile))
        {
        }

        using var writer = Raw(DbFile);
        Exec(writer, null, "PRAGMA wal_autocheckpoint = 0");
        Exec(writer, null, "PRAGMA journal_mode = WAL");
        Exec(writer, null, "PRAGMA user_version = 9");

        var copy = Path.Combine(_temp.Root, "copy.db");
        File.Copy(DbFile, copy);
        File.Copy(DbFile + "-wal", copy + "-wal");
        var before = File.ReadAllBytes(copy);

        AssertError(copy, false, "was written by a newer version", () => UserDataDatabase.Open(copy));
        Assert.Equal(before, File.ReadAllBytes(copy));
        Assert.True(File.Exists(copy + "-wal"));
    }

    [Fact]
    public void A_write_lock_held_at_startup_stops_the_open()
    {
        using (UserDataDatabase.Open(DbFile))
        {
        }

        using var holder = Raw(DbFile);
        Exec(holder, null, "BEGIN IMMEDIATE");

        AssertError(DbFile, false, Locked(DbFile), () => UserDataDatabase.Open(DbFile));
        using var cacheOnly = UserDataDatabase.Open(DbFile, UserDataAccess.CacheOnly);
        Assert.Equal(UserDataAccess.CacheOnly, cacheOnly.Access);
    }

    [Fact]
    public void A_write_lock_held_by_another_program_is_reported_as_locked()
    {
        using var db = UserDataDatabase.Open(DbFile);
        using var holder = Raw(DbFile);
        Exec(holder, null, "BEGIN IMMEDIATE");

        AssertError(DbFile, false, Locked(DbFile), () => db.Write(WriteScope.Cache, (c, t) => 0));
    }

    [Fact]
    public void A_failed_user_write_names_the_file()
    {
        using var db = UserDataDatabase.Open(DbFile);

        // A statement against a missing table is SQLITE_ERROR: neither busy nor damage.
        var outside = Assert.Throws<UserDataException>(() =>
            db.Write(WriteScope.User, (c, t) => { Exec(c, t, "INSERT INTO no_such_table(x) VALUES (1)"); return 0; }));
        Assert.Equal(DbFile, outside.FilePath);

        using (var scope = db.BeginUserChange())
        {
            db.Write(WriteScope.User, (c, t) => { Exec(c, t, "INSERT INTO card(id, section, created) VALUES (1, 'Scenery', 'now')"); return 0; });
            var inside = Assert.Throws<UserDataException>(() =>
                db.Write(WriteScope.User, (c, t) => { Exec(c, t, "INSERT INTO no_such_table(x) VALUES (1)"); return 0; }));
            Assert.Equal(DbFile, inside.FilePath);
        }

        // The failed scope rolled back the earlier insert.
        Assert.Equal(0L, db.Read(c =>
        {
            using var cmd = c.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM card";
            return cmd.ExecuteScalar();
        }));
    }

    [Fact]
    public void A_change_scope_disposed_on_another_thread_fails_and_can_still_be_disposed_on_its_own()
    {
        using var db = UserDataDatabase.Open(DbFile);
        var scope = db.BeginUserChange();
        Exception? failure = null;
        var other = new Thread(() =>
        {
            try { scope.Dispose(); }
            catch (Exception ex) { failure = ex; }
        });
        other.Start();
        other.Join();

        Assert.IsType<InvalidOperationException>(failure);

        // The owner thread's dispose still ends the scope and releases the gate: a later change opens on another thread without blocking.
        scope.Dispose();
        var later = new Thread(() => db.BeginUserChange().Dispose()) { IsBackground = true };
        later.Start();
        Assert.True(later.Join(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void Cache_only_access_refuses_user_table_writes()
    {
        using var db = UserDataDatabase.Open(DbFile, UserDataAccess.CacheOnly);
        Assert.Throws<InvalidOperationException>(() => db.Write(WriteScope.User, (c, t) => 0));
        Assert.Equal(0, db.Write(WriteScope.Cache, (c, t) => 0));
    }

    [Fact]
    public void Delete_removes_the_file_and_its_log_and_nothing_else()
    {
        foreach (var name in new[] { "userdata.db", "userdata.db-wal", "userdata.db-shm", "userdata.db.before-rework-1" })
            File.WriteAllText(Path.Combine(_temp.Root, name), "x");

        UserDataDatabase.Delete(DbFile);
        UserDataDatabase.Delete(DbFile);

        Assert.Equal([DbFile + ".before-rework-1"], Directory.GetFiles(_temp.Root));
    }
}

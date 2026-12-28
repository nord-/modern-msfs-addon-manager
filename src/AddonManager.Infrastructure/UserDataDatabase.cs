using System.Globalization;
using Microsoft.Data.Sqlite;

namespace AddonManager.Infrastructure;

/// <summary>What the caller may do with the file. The dev CLI uses <see cref="CacheOnly"/>.</summary>
public enum UserDataAccess { Full, CacheOnly }

/// <summary>Which tables a write touches.</summary>
public enum WriteScope { Cache, User }

/// <summary>
/// The one SQLite file holding the user's data and the scan cache. One connection, one writer in the process.
/// Its one version is <c>PRAGMA user_version</c>. Nothing is repaired: a file that cannot be used throws <see cref="UserDataException"/>.
/// </summary>
public sealed class UserDataDatabase : IDisposable
{
    public const int SchemaVersion = 3;

    private const int SqliteBusy = 5;
    private const int SqliteLocked = 6;
    private const int SqliteCorrupt = 11;
    private const int SqliteNotADb = 26;

    // The provider's shortest wait for a lock: 0 means wait forever.
    private const int TimeoutSeconds = 1;

    private readonly SqliteConnection _db;
    private readonly Lock _gate = new();
    private Change? _change; // guarded by _gate

    private UserDataDatabase(string filePath, UserDataAccess access, SqliteConnection db)
    {
        FilePath = filePath;
        Access = access;
        _db = db;
    }

    public string FilePath { get; }

    public UserDataAccess Access { get; }

    /// <summary>
    /// Opens or creates the file. A file of an earlier schema version gets new cache tables and the user tables it lacks; one from before the rework is set aside under another
    /// name and a new one is created.
    /// </summary>
    public static UserDataDatabase Open(string filePath, UserDataAccess access = UserDataAccess.Full)
    {
        var file = Path.GetFullPath(filePath);
        SqliteConnection? db = null;
        try
        {
            int? version = null; // null: no file, or one without tables
            var old = false;
            if (File.Exists(file))
            {
                // Read-only, and closed before anything is written: it never checkpoints the -wal on close.
                using var ro = Connect(file, SqliteOpenMode.ReadOnly);
                var tables = Column(ro, "SELECT name FROM sqlite_master WHERE type = 'table'");
                if (tables.Count > 0)
                {
                    version = int.Parse(Column(ro, "PRAGMA user_version")[0], CultureInfo.InvariantCulture);
                    // Every file from before the rework has no version and a snapshot_entry table.
                    old = version == 0 && tables.Contains("snapshot_entry");
                    if (version == 0 && !old)
                        throw new UserDataException($"'{file}' is not a user data file.", file, isDamaged: true);
                    if (version > SchemaVersion)
                        throw new UserDataException($"'{file}' was written by a newer version of the app (user data version {version}).", file);
                    // A version alone does not make it ours: another program's file may carry one, and nothing may be written to it.
                    if (version > 0 && !UserDataSchema.UserTableNames.All(tables.Contains))
                        throw new UserDataException($"'{file}' is not a user data file.", file, isDamaged: true);
                }
            }

            if (old)
            {
                if (access == UserDataAccess.CacheOnly)
                    throw new UserDataException($"Run the app once to update '{file}'.", file);
                SetAside(file);
                version = null;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            db = Connect(file, SqliteOpenMode.ReadWriteCreate);

            // Another program holding the write lock stops a full open at startup.
            if (access == UserDataAccess.Full)
            {
                Exec(db, null, "BEGIN IMMEDIATE");
                Exec(db, null, "ROLLBACK");
            }

            Exec(db, null, "PRAGMA journal_mode = WAL");
            Exec(db, null, "PRAGMA foreign_keys = ON");
            if (version != SchemaVersion)
            {
                using var tx = db.BeginTransaction(deferred: false);
                if (version is null)
                    Exec(db, tx, UserDataSchema.UserTables);
                Exec(db, tx, UserDataSchema.CardTagTable);
                ResetCacheTables(db, tx);
                Exec(db, tx, $"PRAGMA user_version = {SchemaVersion}");
                tx.Commit();
            }

            return new UserDataDatabase(file, access, db);
        }
        catch (SqliteException ex)
        {
            db?.Dispose();
            throw Translate(ex, file);
        }
        catch
        {
            db?.Dispose();
            throw;
        }
    }

    /// <summary>Deletes the file and its log, for a damaged file the user chose to give up. A missing one is fine.</summary>
    public static void Delete(string filePath)
    {
        try
        {
            // The file first: when another program holds it, nothing is touched.
            foreach (var side in new[] { "", "-wal", "-shm" })
                File.Delete(filePath + side);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw UserDataException.Unusable(filePath, ex);
        }
    }

    // The log is folded into the file first, so one rename moves everything.
    private static void SetAside(string file)
    {
        try
        {
            using (var db = Connect(file, SqliteOpenMode.ReadWrite))
            {
                // A blocked checkpoint answers busy = 1 instead of throwing, and rows would stay in the log under the old name.
                if (Column(db, "PRAGMA wal_checkpoint(TRUNCATE)")[0] != "0")
                    throw UserDataException.Locked(file);
            }

            var stamp = DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            File.Move(file, $"{file}.before-rework-{stamp}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw UserDataException.Unusable(file, ex);
        }
    }

    private static UserDataException Translate(SqliteException ex, string file) => ex.SqliteErrorCode switch
    {
        SqliteBusy or SqliteLocked => UserDataException.Locked(file),
        SqliteCorrupt or SqliteNotADb => UserDataException.Damaged(file),
        _ => UserDataException.Unusable(file, ex),
    };

    /// <summary>Runs <paramref name="work"/> on the connection; it must not write.</summary>
    internal T Read<T>(Func<SqliteConnection, T> work)
    {
        lock (_gate)
        {
            try
            {
                return work(_db);
            }
            catch (SqliteException ex)
            {
                throw Translate(ex, FilePath);
            }
        }
    }

    /// <summary>
    /// Takes the private lock and the SQLite write lock (<c>BEGIN IMMEDIATE</c>) now and holds both until the returned scope is disposed, so a
    /// change that saves is refused up front when another program holds the file. Re-entrant on the same thread: a nested scope joins the
    /// outer one. A write inside it uses the scope's transaction and does not commit; disposing the outermost scope commits when a write ran
    /// (and none failed) and rolls back otherwise. Thread-affine: dispose it on the thread that opened it, and never await inside it.
    /// </summary>
    internal IDisposable BeginUserChange()
    {
        if (Access == UserDataAccess.CacheOnly)
            throw new InvalidOperationException("This file was opened for the scan cache only.");

        _gate.Enter();
        try
        {
            if (_change is null)
            {
                try
                {
                    _change = new Change(_db.BeginTransaction(deferred: false));
                }
                catch (SqliteException ex)
                {
                    throw Translate(ex, FilePath);
                }
            }

            _change.Depth++;
            return new ChangeHandle(this);
        }
        catch
        {
            _gate.Exit();
            throw;
        }
    }

    /// <summary>A change scope ends only on the thread that opened it: the private lock is thread-affine, so ending it elsewhere must fail before anything commits.</summary>
    private void RequireOwnerThread()
    {
        if (!_gate.IsHeldByCurrentThread)
            throw new InvalidOperationException("A user change scope must be disposed on the thread that opened it.");
    }

    private void EndUserChange()
    {
        RequireOwnerThread();

        // Runs under the private lock taken by BeginUserChange.
        try
        {
            var change = _change!;
            if (--change.Depth > 0)
                return;

            _change = null;
            try
            {
                if (change.Wrote && !change.Failed)
                    change.Tx.Commit();
                else
                    change.Tx.Rollback();
            }
            catch (SqliteException ex)
            {
                throw Translate(ex, FilePath);
            }
            finally
            {
                change.Tx.Dispose();
            }
        }
        finally
        {
            _gate.Exit();
        }
    }

    private sealed class Change(SqliteTransaction tx)
    {
        public SqliteTransaction Tx { get; } = tx;

        public int Depth { get; set; }

        public bool Wrote { get; set; }

        public bool Failed { get; set; }
    }

    private sealed class ChangeHandle(UserDataDatabase owner) : IDisposable
    {
        private bool _done;

        public void Dispose()
        {
            if (_done)
                return;
            // Checked before the scope is marked done, so the owner thread can still dispose it after a foreign thread failed to.
            owner.RequireOwnerThread();
            _done = true;
            owner.EndUserChange();
        }
    }

    /// <summary>Runs <paramref name="work"/> in one immediate transaction and commits it, or inside the open change scope's transaction.</summary>
    internal T Write<T>(WriteScope scope, Func<SqliteConnection, SqliteTransaction, T> work)
    {
        if (scope == WriteScope.User && Access == UserDataAccess.CacheOnly)
            throw new InvalidOperationException("This file was opened for the scan cache only.");

        lock (_gate)
        {
            if (_change is { } change)
            {
                // SQLite has no nested transactions: the scope's one decides. A failed write may be half done, so the scope then rolls back.
                try
                {
                    var inner = work(_db, change.Tx);
                    change.Wrote = true;
                    return inner;
                }
                catch (SqliteException ex)
                {
                    change.Failed = true;
                    throw Translate(ex, FilePath);
                }
                catch
                {
                    change.Failed = true;
                    throw;
                }
            }

            try
            {
                using var tx = _db.BeginTransaction(deferred: false);
                var result = work(_db, tx);
                tx.Commit();
                return result;
            }
            catch (SqliteException ex)
            {
                throw Translate(ex, FilePath);
            }
        }
    }

    /// <summary>Drops and recreates the cache tables.</summary>
    internal void ResetCache() => Write(WriteScope.Cache, (c, t) =>
    {
        ResetCacheTables(c, t);
        return 0;
    });

    public void Dispose()
    {
        lock (_gate)
            _db.Dispose();
    }

    // Microsoft.Data.Sqlite sets the busy handler from the command timeout (from DefaultTimeout) before every command,
    // so a PRAGMA busy_timeout would be overridden.
    private static SqliteConnection Connect(string file, SqliteOpenMode mode)
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Mode = mode, Pooling = false, DefaultTimeout = TimeoutSeconds }.ToString());
        try
        {
            db.Open();
            return db;
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }

    private static void ResetCacheTables(SqliteConnection db, SqliteTransaction tx)
    {
        Exec(db, tx, UserDataSchema.DropCacheTables);
        Exec(db, tx, UserDataSchema.CacheTables);
    }

    private static List<string> Column(SqliteConnection db, string sql)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        using var reader = cmd.ExecuteReader();
        var rows = new List<string>();
        while (reader.Read())
            rows.Add(Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture)!);
        return rows;
    }

    private static void Exec(SqliteConnection db, SqliteTransaction? tx, string sql)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}

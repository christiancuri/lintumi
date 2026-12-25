using Microsoft.Data.Sqlite;

namespace Lintumi.Core;

/// <summary>
/// The records as the server gave them. Texts, numbers and names stay in their envelopes, so what is on disk is encrypted
/// with keys that only the secret store has. Times and ids are not, as on the server.
/// </summary>
internal sealed class RecordStore : IDisposable
{
    private const string FileName = "records.sqlite";
    private const int Corrupt = 11;
    private const int NotADatabase = 26;

    private readonly string? _directory;
    private readonly Database _db;

    /// <param name="directory">Null keeps everything in memory.</param>
    /// <param name="deviceId">Whose records these are: those left by another link are dropped.</param>
    public RecordStore(string? directory, string deviceId)
    {
        _directory = directory;
        if (directory is not null)
        {
            Directory.CreateDirectory(directory);
        }

        try
        {
            _db = Open(directory, deviceId);
        }
        catch (SqliteException error) when (directory is not null && error.SqliteErrorCode is (Corrupt or NotADatabase))
        {
            // A damaged file would stop the app for good, and the server has the records.
            DeleteFiles(directory!);
            _db = Open(directory, deviceId);
        }
    }

    /// <summary>What only this PC knows about a conversation.</summary>
    public sealed record LocalState(long ReadUpTo = 0, long? ArchivedAt = null);

    /// <param name="IsLocal">The server does not have it yet.</param>
    /// <param name="IsDismissed">The user, or its message, made it unnecessary to show.</param>
    public sealed record StoredCommand(Command Command, bool IsLocal, bool IsDismissed);

    public long Seq
    {
        get => _db.Query("SELECT value FROM meta WHERE key = 'seq'", row => row.GetInt64(0)).FirstOrDefault();
        set => _db.Execute("INSERT OR REPLACE INTO meta VALUES ('seq', $1)", value);
    }

    /// <summary>Set once the first full read ended: before that, everything is history.</summary>
    public bool HasHistory => _db.Query("SELECT value FROM meta WHERE key = 'history'", row => row.GetInt64(0)).Count > 0;

    /// <summary>When that first read ended, in milliseconds.</summary>
    public long HistoryEnd => _db.Query("SELECT value FROM meta WHERE key = 'history_end'", row => row.GetInt64(0)).FirstOrDefault();

    public void SetHasHistory(long end) => _db.Execute("INSERT OR REPLACE INTO meta VALUES ('history', 1), ('history_end', $1)", end);

    public void Transaction(Action work) => _db.Transaction(work);

    // Messages, contacts and SIMs

    public List<Message> Messages() => Known(_db.Query("SELECT id, conversation, direction, at, read, status, payload, seq FROM messages", row =>
        Wire<Direction>.Parse(row.GetString(2)) is { } direction && Wire<MessageStatus>.Parse(row.GetString(5)) is { } status
            ? new Message
            {
                Id = row.GetString(0),
                ConversationId = row.GetString(1),
                Direction = direction,
                At = row.GetInt64(3),
                Read = row.GetInt64(4) == 1,
                Status = status,
                Payload = row.GetString(6),
                Seq = row.GetInt64(7),
            }
            : null));

    public void Put(Message message)
    {
        _db.Execute(
            "INSERT OR REPLACE INTO messages VALUES ($1, $2, $3, $4, $5, $6, $7, $8)",
            message.Id,
            message.ConversationId,
            Wire<Direction>.Name(message.Direction),
            message.At,
            message.Read,
            Wire<MessageStatus>.Name(message.Status),
            message.Payload,
            message.Seq);
        _db.Execute("DELETE FROM tombstones WHERE id = $1", message.Id);
    }

    public void DeleteMessage(string id)
    {
        _db.Execute("DELETE FROM messages WHERE id = $1", id);
        _db.Execute("INSERT OR IGNORE INTO tombstones VALUES ($1)", id);
    }

    public List<string> Tombstones() => _db.Query("SELECT id FROM tombstones", row => row.GetString(0));

    public List<Contact> Contacts() => _db.Query(
        "SELECT id, payload, seq FROM contacts",
        row => new Contact { Id = row.GetString(0), Payload = row.GetString(1), Seq = row.GetInt64(2) });

    public void Put(Contact contact) =>
        _db.Execute("INSERT OR REPLACE INTO contacts VALUES ($1, $2, $3)", contact.Id, contact.Payload, contact.Seq);

    public void DeleteContact(string id) => _db.Execute("DELETE FROM contacts WHERE id = $1", id);

    public List<SimRecord> Sims() => _db.Query(
        "SELECT id, payload, seq FROM sims",
        row => new SimRecord { Id = row.GetString(0), Payload = row.GetString(1), Seq = row.GetInt64(2) });

    public void Put(SimRecord sim) => _db.Execute("INSERT OR REPLACE INTO sims VALUES ($1, $2, $3)", sim.Id, sim.Payload, sim.Seq);

    public void DeleteSim(string id) => _db.Execute("DELETE FROM sims WHERE id = $1", id);

    // Commands

    /// <summary>All of them, oldest first, or the one with this id.</summary>
    public List<StoredCommand> Commands(string? id = null) => Known(_db.Query(
        """
        SELECT id, type, payload, state, error, message, created, expires, device, seq, local, dismissed FROM commands
        WHERE $1 IS NULL OR id = $1 ORDER BY created
        """,
        row => Wire<CommandType>.Parse(row.GetString(1)) is { } type && Wire<CommandState>.Parse(row.GetString(3)) is { } state
            ? new StoredCommand(
                new Command
                {
                    Id = row.GetString(0),
                    Type = type,
                    Payload = row.GetString(2),
                    State = state,
                    ErrorCode = Text(row, 4),
                    MessageId = Text(row, 5),
                    CreatedAt = row.GetInt64(6),
                    ExpiresAt = row.GetInt64(7),
                    DeviceId = row.GetString(8),
                    Seq = row.GetInt64(9),
                },
                row.GetInt64(10) == 1,
                row.GetInt64(11) == 1)
            : null,
        id));

    /// <summary>The answer of a POST and the sync can cross: the higher <c>seq</c> wins.</summary>
    public void Put(Command command, bool isLocal) => _db.Execute(
        """
        INSERT INTO commands VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, 0)
        ON CONFLICT(id) DO UPDATE SET state = excluded.state, error = excluded.error, message = excluded.message,
            created = excluded.created, seq = excluded.seq, local = excluded.local WHERE excluded.seq >= seq
        """,
        command.Id,
        Wire<CommandType>.Name(command.Type),
        command.Payload,
        Wire<CommandState>.Name(command.State),
        command.ErrorCode,
        command.MessageId,
        command.CreatedAt,
        command.ExpiresAt,
        command.DeviceId,
        command.Seq,
        isLocal);

    public void DismissCommand(string id) => _db.Execute("UPDATE commands SET dismissed = 1 WHERE id = $1", id);

    // Local state

    public Dictionary<string, LocalState> LocalStates() => _db.Query(
        "SELECT id, read_up_to, archived_at FROM conversations",
        row => (Id: row.GetString(0), State: new LocalState(row.GetInt64(1), row.IsDBNull(2) ? null : row.GetInt64(2))))
        .ToDictionary(row => row.Id, row => row.State, StringComparer.Ordinal);

    public void Put(LocalState state, string conversationId) =>
        _db.Execute("INSERT OR REPLACE INTO conversations VALUES ($1, $2, $3)", conversationId, state.ReadUpTo, state.ArchivedAt);

    // Life

    /// <summary>Closes the store and deletes its files.</summary>
    public void Remove()
    {
        Dispose();
        if (_directory is not null)
        {
            DeleteFiles(_directory);
        }
    }

    public void Dispose() => _db.Dispose();

    private static List<T> Known<T>(List<T?> rows)
        where T : class => [.. rows.OfType<T>()];

    private static string? Text(SqliteDataReader row, int column) => row.IsDBNull(column) ? null : row.GetString(column);

    private static void DeleteFiles(string directory)
    {
        foreach (var suffix in (string[])["", "-wal", "-shm"])
        {
            FileRetry.Run(() => File.Delete(Path.Combine(directory, FileName + suffix)));
        }
    }

    private static Database Open(string? directory, string deviceId)
    {
        var db = new Database(directory is null ? ":memory:" : Path.Combine(directory, FileName));
        try
        {
            Migrate(db);
            Claim(db, deviceId);
            return db;
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }

    private static void Migrate(Database db)
    {
        // As a query: it answers with a row, and in memory with another mode.
        _ = db.Query("PRAGMA journal_mode = WAL", row => row.GetString(0));
        _ = db.Query("PRAGMA secure_delete = ON", row => row.GetInt64(0));
        db.Execute(
            """
            CREATE TABLE IF NOT EXISTS meta (key TEXT PRIMARY KEY, value INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS owner (device TEXT PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS messages (id TEXT PRIMARY KEY, conversation TEXT NOT NULL, direction TEXT NOT NULL,
                at INTEGER NOT NULL, read INTEGER NOT NULL, status TEXT NOT NULL, payload TEXT NOT NULL, seq INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS contacts (id TEXT PRIMARY KEY, payload TEXT NOT NULL, seq INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS commands (id TEXT PRIMARY KEY, type TEXT NOT NULL, payload TEXT NOT NULL, state TEXT NOT NULL,
                error TEXT, message TEXT, created INTEGER NOT NULL, expires INTEGER NOT NULL, device TEXT NOT NULL, seq INTEGER NOT NULL,
                local INTEGER NOT NULL DEFAULT 0, dismissed INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE IF NOT EXISTS tombstones (id TEXT PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS conversations (id TEXT PRIMARY KEY, read_up_to INTEGER NOT NULL, archived_at INTEGER);
            """);
        // Versions up to 0.3.0 did not write down when the first read ended: the newest text they have is close enough.
        db.Execute(
            """
            INSERT INTO meta SELECT 'history_end', COALESCE((SELECT MAX(at) FROM messages), CAST(strftime('%s', 'now') AS INTEGER) * 1000)
            WHERE EXISTS (SELECT 1 FROM meta WHERE key = 'history') AND NOT EXISTS (SELECT 1 FROM meta WHERE key = 'history_end')
            """);
        if (db.Query("SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'sims'", row => row.GetInt64(0)).Count == 0)
        {
            // Versions up to 0.3.0 read past the SIMs without keeping them. Reading from the start again brings them, and
            // changes nothing else: every record comes in its newest state.
            db.Transaction(() => db.Execute(
                "CREATE TABLE sims (id TEXT PRIMARY KEY, payload TEXT NOT NULL, seq INTEGER NOT NULL); DELETE FROM meta WHERE key = 'seq';"));
        }
    }

    /// <summary>
    /// If the files of an old link could not be deleted, its reading position would make this one skip changes.
    /// </summary>
    private static void Claim(Database db, string deviceId)
    {
        var owner = db.Query("SELECT device FROM owner", row => row.GetString(0));
        if (owner is [var known] && known == deviceId)
        {
            return;
        }

        db.Transaction(() =>
        {
            db.Execute(
                """
                DELETE FROM meta; DELETE FROM owner; DELETE FROM messages; DELETE FROM contacts; DELETE FROM sims;
                DELETE FROM commands; DELETE FROM tombstones; DELETE FROM conversations;
                """);
            db.Execute("INSERT INTO owner VALUES ($1)", deviceId);
        });
    }
}

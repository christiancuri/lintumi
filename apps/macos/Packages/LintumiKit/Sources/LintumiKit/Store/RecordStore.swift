import Foundation

/// The records as the server gave them. Texts, numbers and names stay in their envelopes, so what is on
/// disk is encrypted with keys that only the Keychain has. Times and ids are not, as on the server.
final class RecordStore {
    /// What only this Mac knows about a conversation.
    struct LocalState: Equatable {
        var readUpTo: Int64 = 0
        var archivedAt: Int64?
    }

    struct StoredCommand: Equatable {
        var command: Command
        /// The server does not have it yet.
        var isLocal: Bool
        /// The user, or its message, made it unnecessary to show.
        var isDismissed: Bool
    }

    private let db: SQLite

    /// `deviceID` is this link's. Without a `directory`, everything stays in memory.
    init(directory: URL?, deviceID: String) throws {
        guard let directory else {
            db = try SQLite(path: ":memory:")
            try migrate()
            return
        }
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
        db = try SQLite(path: directory.appending(path: Self.fileName).path(percentEncoded: false))
        try migrate()
        try claim(deviceID)
    }

    /// If the files of an old link could not be deleted, its reading position would make this one skip changes.
    private func claim(_ deviceID: String) throws {
        let owner = try db.run("SELECT device FROM owner").first?[0].text
        guard owner != deviceID else { return }
        try transaction {
            // Files from before 0.2.0 have no owner: they are of the link in use.
            if owner != nil {
                for table in ["owner", "meta", "messages", "contacts", "sims", "commands", "tombstones", "conversations"] { try db.run("DELETE FROM \(table)") }
            }
            try db.run("INSERT INTO owner VALUES (?)", [.text(deviceID)])
        }
    }

    private static let fileName = "records.sqlite"

    static func remove(directory: URL) throws {
        for name in [fileName, fileName + "-wal", fileName + "-shm"] {
            let url = directory.appending(path: name)
            if FileManager.default.fileExists(atPath: url.path(percentEncoded: false)) { try FileManager.default.removeItem(at: url) }
        }
    }

    private func migrate() throws {
        try db.script("""
        PRAGMA journal_mode = WAL;
        PRAGMA secure_delete = ON;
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
        """)
        try addSIMs()
    }

    /// Up to 0.3.0 the SIMs were read and dropped, so everything is read once more from the start. What is here stays.
    private func addSIMs() throws {
        guard try db.run("SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'sims'").isEmpty else { return }
        try transaction {
            try db.run("CREATE TABLE sims (id TEXT PRIMARY KEY, payload TEXT NOT NULL, seq INTEGER NOT NULL)")
            try db.run("DELETE FROM meta WHERE key = 'seq'")
            // It was only a mark. What came before the newest text here is not news.
            try db.run("UPDATE meta SET value = MAX(value, (SELECT COALESCE(MAX(at), 0) FROM messages)) WHERE key = 'history'")
        }
    }

    func transaction<Result>(_ body: () throws -> Result) throws -> Result { try db.transaction(body) }

    // MARK: - Reading position

    var seq: Int64 {
        get throws { try db.run("SELECT value FROM meta WHERE key = 'seq'").first?[0].int ?? 0 }
    }

    /// When the first full read ended. Before that, and for what is older, everything is history.
    var historyEnd: Int64? {
        get throws { try db.run("SELECT value FROM meta WHERE key = 'history'").first?[0].int }
    }

    var hasHistory: Bool { get throws { try historyEnd != nil } }

    func setSeq(_ seq: Int64) throws { try db.run("INSERT OR REPLACE INTO meta VALUES ('seq', ?)", [.int(seq)]) }
    func setHistoryEnd(_ date: Date) throws { try db.run("INSERT OR REPLACE INTO meta VALUES ('history', ?)", [.int(date.milliseconds)]) }

    // MARK: - Messages, contacts and SIMs

    func messages() throws -> [Message] {
        try db.run("SELECT id, conversation, direction, at, read, status, payload, seq FROM messages").compactMap { row in
            guard let id = row[0].text, let conversation = row[1].text, let direction = row[2].text.flatMap(Direction.init),
                  let status = row[5].text.flatMap(MessageStatus.init), let payload = row[6].text else { return nil }
            return Message(
                id: id, conversationId: conversation, direction: direction, at: row[3].int, read: row[4].int == 1,
                status: status, payload: payload, seq: row[7].int
            )
        }
    }

    func put(_ message: Message) throws {
        try db.run("INSERT OR REPLACE INTO messages VALUES (?, ?, ?, ?, ?, ?, ?, ?)", [
            .text(message.id), .text(message.conversationId), .text(message.direction.rawValue), .int(message.at), .bool(message.read),
            .text(message.status.rawValue), .text(message.payload), .int(message.seq),
        ])
        try db.run("DELETE FROM tombstones WHERE id = ?", [.text(message.id)])
    }

    func deleteMessage(_ id: String) throws {
        try db.run("DELETE FROM messages WHERE id = ?", [.text(id)])
        try db.run("INSERT OR IGNORE INTO tombstones VALUES (?)", [.text(id)])
    }

    func tombstones() throws -> Set<String> { try Set(db.run("SELECT id FROM tombstones").compactMap(\.[0].text)) }

    func contacts() throws -> [Contact] {
        try db.run("SELECT id, payload, seq FROM contacts").compactMap { row in
            guard let id = row[0].text, let payload = row[1].text else { return nil }
            return Contact(id: id, payload: payload, seq: row[2].int)
        }
    }

    func put(_ contact: Contact) throws {
        try db.run("INSERT OR REPLACE INTO contacts VALUES (?, ?, ?)", [.text(contact.id), .text(contact.payload), .int(contact.seq)])
    }

    func deleteContact(_ id: String) throws { try db.run("DELETE FROM contacts WHERE id = ?", [.text(id)]) }

    func sims() throws -> [SIMRecord] {
        try db.run("SELECT id, payload, seq FROM sims").compactMap { row in
            guard let id = row[0].text, let payload = row[1].text else { return nil }
            return SIMRecord(id: id, payload: payload, seq: row[2].int)
        }
    }

    func put(_ sim: SIMRecord) throws {
        try db.run("INSERT OR REPLACE INTO sims VALUES (?, ?, ?)", [.text(sim.id), .text(sim.payload), .int(sim.seq)])
    }

    func deleteSIM(_ id: String) throws { try db.run("DELETE FROM sims WHERE id = ?", [.text(id)]) }

    // MARK: - Commands

    /// All of them, oldest first, or the one with this id.
    func commands(id: String? = nil) throws -> [StoredCommand] {
        try db.run("""
        SELECT id, type, payload, state, error, message, created, expires, device, seq, local, dismissed FROM commands
        WHERE ?1 IS NULL OR id = ?1 ORDER BY created
        """, [.optional(id)]).compactMap { row in
            guard let id = row[0].text, let type = row[1].text.flatMap(CommandType.init), let payload = row[2].text,
                  let state = row[3].text.flatMap(CommandState.init), let device = row[8].text else { return nil }
            let command = Command(
                id: id, type: type, payload: payload, state: state, errorCode: row[4].text, messageId: row[5].text,
                createdAt: row[6].int, expiresAt: row[7].int, deviceId: device, seq: row[9].int
            )
            return StoredCommand(command: command, isLocal: row[10].int == 1, isDismissed: row[11].int == 1)
        }
    }

    /// The answer of a POST and the sync can cross: the higher `seq` wins.
    func put(_ command: Command, isLocal: Bool) throws {
        try db.run("""
        INSERT INTO commands VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 0)
        ON CONFLICT(id) DO UPDATE SET state = excluded.state, error = excluded.error, message = excluded.message,
            created = excluded.created, seq = excluded.seq, local = excluded.local WHERE excluded.seq >= seq
        """, [
            .text(command.id), .text(command.type.rawValue), .text(command.payload), .text(command.state.rawValue),
            .optional(command.errorCode), .optional(command.messageId), .int(command.createdAt), .int(command.expiresAt),
            .text(command.deviceId), .int(command.seq), .bool(isLocal),
        ])
    }

    func dismissCommand(_ id: String) throws { try db.run("UPDATE commands SET dismissed = 1 WHERE id = ?", [.text(id)]) }

    // MARK: - Local state

    func localStates() throws -> [String: LocalState] {
        var states: [String: LocalState] = [:]
        for row in try db.run("SELECT id, read_up_to, archived_at FROM conversations") {
            guard let id = row[0].text else { continue }
            var archivedAt: Int64?
            if case let .int(value) = row[2] { archivedAt = value }
            states[id] = LocalState(readUpTo: row[1].int, archivedAt: archivedAt)
        }
        return states
    }

    func put(_ state: LocalState, conversation: String) throws {
        try db.run("INSERT OR REPLACE INTO conversations VALUES (?, ?, ?)", [
            .text(conversation), .int(state.readUpTo), state.archivedAt.map { .int($0) } ?? .null,
        ])
    }
}

import Foundation

/// What the windows ask for. The sync engine does it for real, the demo pretends.
public protocol Messaging: Sendable {
    /// Hands a text to the phone. Returns the id of the command.
    func send(to addresses: [String], body: String, sim: SIMChoice?) async throws -> String
    func cancel(command id: String) async throws
    /// Forgets a text that was not sent.
    func dismiss(command id: String) async throws
    func markRead(conversation id: String) async throws
    func delete(conversation id: String) async throws
    func delete(message id: String) async throws
    func setArchived(_ archived: Bool, conversation id: String) async throws
    func attachment(_ id: String) async throws -> Data
}

public enum SyncEvent: Sendable {
    case inbox(Inbox)
    case phone(PhoneStatus)
    case connected(Bool)
    case synced(Date)
    /// A text that just came in, with the name of who sent it.
    case arrived(ChatItem, sender: String)
    /// Older texts nobody has read, that came in after this Mac or the phone was offline.
    case missed([ChatItem])
    /// The server gave a key that may not be the phone's. It is not used, and only linking again helps.
    /// False once a good one is accepted.
    case keyRefused(Bool)
    /// The phone unlinked this Mac. Everything here is already gone.
    case ended
}

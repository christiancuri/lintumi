import Foundation

/// Where a text of the user is. It is never "sent" before the phone says so.
public enum Delivery: Equatable, Sendable {
    case waitingServer, waitingPhone, sending, sent, delivered, expired, uncertain
    case failed(code: String?)

    public var needsAttention: Bool {
        switch self {
        case .failed, .expired, .uncertain: true
        default: false
        }
    }
}

/// One bubble: a message of the phone, or a command that has no message yet.
public struct ChatItem: Identifiable, Equatable, Sendable {
    public var id: String
    public var conversationID: String
    public var date: Date
    /// Nil for a text that came in.
    public var delivery: Delivery?
    public var body: String
    public var from: String?
    public var sim: Int?
    /// The record of the line. Texts from before 0.4.0 do not have it.
    public var simID: String?
    public var attachments: [Attachment]
    public var code: String?
    public var isUnread: Bool
    /// The command behind it, while there is no message.
    public var commandID: String?
    /// The command that made it, also when there is a message.
    public var originID: String?
    /// The phone was asked to delete it.
    public var isDeleting: Bool

    public var isIncoming: Bool { delivery == nil }
}

public struct Conversation: Identifiable, Equatable, Sendable {
    public var id: String
    public var addresses: [String]
    /// Contact names, or nil for the addresses without one.
    public var names: [String?]
    public var items: [ChatItem]
    public var unread: Int
    public var isArchived: Bool
    public var isDeleting: Bool

    public var last: ChatItem? { items.last }
    public var lastCode: String? { last?.code }
    public var isGroup: Bool { addresses.count > 1 }
    public var canReply: Bool { !addresses.isEmpty && addresses.allSatisfy(Addresses.canReply) }
    public var isPerson: Bool { !addresses.isEmpty && addresses.allSatisfy(Addresses.isPhone) }
    public var isKnown: Bool { names.contains { $0 != nil } }
    /// The newest text that says which SIM it used.
    public var lastWithSIM: ChatItem? { items.last { $0.sim != nil || $0.simID != nil } }
    public var sim: Int? { items.last { $0.sim != nil }?.sim }

    public var title: String {
        zip(addresses, names).map { $1 ?? Addresses.format($0) }.joined(separator: ", ")
    }
}

public struct Person: Identifiable, Equatable, Sendable {
    public var id: String { address }
    public var name: String
    public var address: String

    public init(name: String, address: String) {
        self.name = name
        self.address = address
    }
}

/// Everything the windows show, built in one pass from the decrypted records.
public struct Inbox: Equatable, Sendable {
    public var conversations: [Conversation] = []
    public var people: [Person] = []
    /// Every line the phone told us about. Empty with a phone up to 0.3.0.
    public var lines: [Line] = []
    /// A SIM 2 was seen: the choice is worth showing.
    public var hasTwoSIMs = false

    public init() {}

    public var unread: Int { conversations.reduce(0) { $0 + ($1.isArchived ? 0 : $1.unread) } }

    public func conversation(_ id: String?) -> Conversation? { conversations.first { $0.id == id } }

    /// Texts with a code, newest first.
    public func codes(since date: Date) -> [ChatItem] {
        conversations.flatMap { $0.items.filter { $0.code != nil && $0.date >= date } }.sorted { $0.date > $1.date }
    }

    /// The conversation of these people, whatever way their numbers were typed.
    public func conversation(with addresses: [String]) -> Conversation? {
        let exact = conversations.first { Set($0.addresses) == Set(addresses) }
        if let exact { return exact }
        let matches = conversations.filter { known in
            known.addresses.count == addresses.count
                && addresses.allSatisfy { typed in known.addresses.contains { Addresses.mayBeSame(typed, $0) } }
        }
        return matches.count == 1 ? matches[0] : nil
    }

    public func name(of address: String) -> String? { people.first { $0.address == address }?.name }
}

/// A record after decryption.
public struct PlainMessage: Equatable, Sendable {
    public var message: Message
    public var payload: MessagePayload

    public init(message: Message, payload: MessagePayload) {
        self.message = message
        self.payload = payload
    }
}

public struct PlainCommand: Equatable, Sendable {
    public enum Content: Equatable, Sendable {
        case send(SendPayload)
        case delete(DeletePayload)
        case other
    }

    public var command: Command
    public var content: Content
    public var isLocal: Bool

    public init(command: Command, content: Content, isLocal: Bool) {
        self.command = command
        self.content = content
        self.isLocal = isLocal
    }
}

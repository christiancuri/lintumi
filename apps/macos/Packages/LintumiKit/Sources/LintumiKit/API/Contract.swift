import Foundation

/// The wire types of docs/api.md. Times are milliseconds since the epoch.
public enum CommandType: String, Codable, Sendable { case send, markRead = "mark_read", delete }

public enum CommandState: String, Codable, Sendable {
    case queued, accepted, sent, delivered, failed, expired, uncertain

    /// The phone has not finished with it yet.
    public var isActive: Bool { self == .queued || self == .accepted }
}

public enum Direction: String, Codable, Sendable { case incoming = "in", outgoing = "out" }

public enum MessageStatus: String, Codable, Sendable { case received, pending, sent, delivered, failed }

public struct Message: Codable, Equatable, Sendable {
    public var id: String
    public var conversationId: String
    public var direction: Direction
    public var at: Int64
    public var read: Bool
    public var status: MessageStatus
    public var payload: String
    public var seq: Int64

    public init(
        id: String, conversationId: String, direction: Direction, at: Int64, read: Bool, status: MessageStatus, payload: String, seq: Int64
    ) {
        self.id = id
        self.conversationId = conversationId
        self.direction = direction
        self.at = at
        self.read = read
        self.status = status
        self.payload = payload
        self.seq = seq
    }
}

public struct Contact: Codable, Equatable, Sendable {
    public var id: String
    public var payload: String
    public var seq: Int64
}

/// A line of the phone. What it is called is inside the envelope.
public struct SIMRecord: Codable, Equatable, Sendable {
    public var id: String
    public var payload: String
    public var seq: Int64
}

public struct Command: Codable, Equatable, Sendable {
    public var id: String
    public var type: CommandType
    public var payload: String
    public var state: CommandState
    public var errorCode: String?
    public var messageId: String?
    public var createdAt: Int64
    public var expiresAt: Int64
    public var deviceId: String
    public var seq: Int64

    public init(
        id: String, type: CommandType, payload: String, state: CommandState, errorCode: String?, messageId: String?,
        createdAt: Int64, expiresAt: Int64, deviceId: String, seq: Int64
    ) {
        self.id = id
        self.type = type
        self.payload = payload
        self.state = state
        self.errorCode = errorCode
        self.messageId = messageId
        self.createdAt = createdAt
        self.expiresAt = expiresAt
        self.deviceId = deviceId
        self.seq = seq
    }
}

/// A changed record, or the trace of a deleted one.
public enum Change<Record: Codable & Sendable>: Decodable, Sendable {
    case upsert(Record)
    case deleted(id: String)

    private struct Tombstone: Decodable { let id: String; let deleted: Bool? }

    public init(from decoder: any Decoder) throws {
        let tombstone = try Tombstone(from: decoder)
        self = tombstone.deleted == true ? .deleted(id: tombstone.id) : try .upsert(Record(from: decoder))
    }
}

/// Skips what it cannot read: one odd record must not stop the sync.
struct Lossy<Element: Decodable & Sendable>: Decodable, Sendable {
    let values: [Element]

    private struct Slot: Decodable {
        let value: Element?
        init(from decoder: any Decoder) { value = try? Element(from: decoder) }
    }

    init(from decoder: any Decoder) throws { values = try [Slot](from: decoder).compactMap(\.value) }
}

public struct Changes: Decodable, Sendable {
    let messages: Lossy<Change<Message>>
    let contacts: Lossy<Change<Contact>>
    /// Nil from a server up to 0.3.0.
    let sims: Lossy<Change<SIMRecord>>?
    let commands: Lossy<Command>
    let seq: Int64
    let hasMore: Bool
}

public struct Device: Codable, Equatable, Sendable {
    public var id: String
    public var kind: String
    public var name: String
    public var createdAt: Int64
    public var lastSeenAt: Int64
    public var current: Bool
}

struct DevicesResponse: Decodable, Sendable { let devices: [Device]; let epoch: Int }

struct User: Codable, Sendable { let id: String; let email: String }

struct Session: Codable, Sendable {
    let accessToken: String
    let refreshToken: String
    let user: User
    let device: Device
}

struct ClaimedPairing: Decodable, Sendable { let session: Session; let publicKey: String; let wrapped: String }

struct CreatedPairing: Decodable, Sendable { let id: String; let pollToken: String; let expiresAt: Int64 }

struct DeviceKey: Decodable, Sendable { let epoch: Int; let publicKey: String; let wrapped: String }

public struct PhoneStatus: Codable, Equatable, Sendable {
    public var online: Bool
    public var lastSeenAt: Int64?

    public init(online: Bool, lastSeenAt: Int64?) {
        self.online = online
        self.lastSeenAt = lastSeenAt
    }
}

// MARK: - What the envelopes hold

public struct Attachment: Codable, Equatable, Hashable, Sendable, Identifiable {
    public var id: String
    public var mime: String
    public var name: String
    public var size: Int

    public init(id: String, mime: String, name: String, size: Int) {
        self.id = id
        self.mime = mime
        self.name = name
        self.size = size
    }

    public var isImage: Bool { mime.lowercased().hasPrefix("image/") }
}

public struct MessagePayload: Codable, Equatable, Sendable {
    public var addresses: [String]
    public var from: String?
    public var body: String
    public var sim: Int?
    /// The record of the line. Phones up to 0.3.0 leave it out.
    public var simId: String?
    public var commandId: String?
    public var attachments: [Attachment]?

    public init(
        addresses: [String], from: String?, body: String, sim: Int?, simId: String? = nil, commandId: String? = nil, attachments: [Attachment]? = nil
    ) {
        self.addresses = addresses
        self.from = from
        self.body = body
        self.sim = sim
        self.simId = simId
        self.commandId = commandId
        self.attachments = attachments
    }
}

public struct ContactPayload: Codable, Equatable, Sendable {
    public var address: String
    public var name: String

    public init(address: String, name: String) {
        self.address = address
        self.name = name
    }
}

public enum SIMColor: String, Codable, CaseIterable, Sendable { case blue, violet, pink, green, gray }

public struct SIMPayload: Codable, Equatable, Sendable {
    /// Where it is now; nil when it is not in the phone.
    public var slot: Int?
    public var label: String?
    public var carrier: String?
    public var number: String?
    public var color: SIMColor

    public init(slot: Int?, label: String? = nil, carrier: String? = nil, number: String? = nil, color: SIMColor = .gray) {
        self.slot = slot
        self.label = label
        self.carrier = carrier
        self.number = number
        self.color = color
    }

    /// A color this version does not know becomes gray.
    public init(from decoder: any Decoder) throws {
        let container = try decoder.container(keyedBy: CodingKeys.self)
        slot = try container.decodeIfPresent(Int.self, forKey: .slot)
        label = try container.decodeIfPresent(String.self, forKey: .label)
        carrier = try container.decodeIfPresent(String.self, forKey: .carrier)
        number = try container.decodeIfPresent(String.self, forKey: .number)
        color = (try? container.decode(SIMColor.self, forKey: .color)) ?? .gray
    }
}

public struct SendPayload: Codable, Equatable, Sendable {
    public var addresses: [String]
    public var body: String
    public var sim: Int?
    /// The line to send with. It wins over `sim`, whose SIM may have changed.
    public var simId: String?

    public init(addresses: [String], body: String, sim: Int?, simId: String? = nil) {
        self.addresses = addresses
        self.body = body
        self.sim = sim
        self.simId = simId
    }

    /// The contract wants `sim: null`, not a missing field.
    public func encode(to encoder: any Encoder) throws {
        var container = encoder.container(keyedBy: CodingKeys.self)
        try container.encode(addresses, forKey: .addresses)
        try container.encode(body, forKey: .body)
        try container.encode(sim, forKey: .sim)
        try container.encodeIfPresent(simId, forKey: .simId)
    }
}

struct MarkReadPayload: Codable, Sendable { let conversationId: String; let upTo: Int64 }

public struct DeletePayload: Codable, Equatable, Sendable {
    public var messageIds: [String]?
    public var conversationId: String?

    public init(messageIds: [String]) { self.messageIds = messageIds }
    public init(conversationId: String) { self.conversationId = conversationId }
}

import Foundation

extension Inbox {
    /// The server removes a command after this long, and does not say so.
    static let commandKept: TimeInterval = 7 * 24 * 3600

    /// `readUpTo` and `archivedAt` are by conversation id.
    public static func build(
        messages: some Collection<PlainMessage>, people: [Person], commands: [PlainCommand], sims: [String: SIMPayload] = [:],
        readUpTo: [String: Int64] = [:], archivedAt: [String: Int64] = [:], deletedIDs: Set<String> = [],
        now: Date = Date()
    ) -> Inbox {
        let commands = commands.map { settled($0, now: now) }
        var inbox = Inbox()
        inbox.people = people.sorted { $0.name.localizedStandardCompare($1.name) == .orderedAscending }
        inbox.lines = Line.named(sims)
        let names = Dictionary(people.map { ($0.address, $0.name) }, uniquingKeysWith: { first, _ in first })
        let deleting = Deleting(commands)
        let failed = commands.filter { $0.command.state == .failed }
        let failedIDs = Set(failed.map(\.command.id) + failed.compactMap(\.command.messageId))
        let unknown = commands.filter { $0.command.state == .uncertain || $0.command.state == .expired }
        let unknownIDs = Set(unknown.map(\.command.id) + unknown.compactMap(\.command.messageId))

        var groups: [String: [PlainMessage]] = [:]
        var done = deletedIDs
        for plain in messages {
            groups[plain.message.conversationId, default: []].append(plain)
            done.insert(plain.message.id)
            if let id = plain.payload.commandId { done.insert(id) }
            if plain.payload.sim == 2 { inbox.hasTwoSIMs = true }
        }

        for (id, group) in groups {
            let sorted = group.sorted { ($0.message.at, $0.message.seq) < ($1.message.at, $1.message.seq) }
            let read = readUpTo[id] ?? 0
            let items = sorted.map { plain in
                var item = item(plain, readUpTo: read, deleting: deleting)
                // The failure may come before the phone's record of the text says so.
                let hasFailed = failedIDs.contains(item.id) || plain.payload.commandId.map(failedIDs.contains) == true
                if hasFailed, item.delivery == .sending || item.delivery == .sent { item.delivery = .failed(code: nil) }
                // It did start, as it has a message, but nobody knows how it ended.
                let isUnknown = unknownIDs.contains(item.id) || plain.payload.commandId.map(unknownIDs.contains) == true
                if isUnknown, item.delivery == .sending { item.delivery = .uncertain }
                return item
            }
            let addresses = sorted.last?.payload.addresses ?? []
            inbox.conversations.append(Conversation(
                id: id, addresses: addresses, names: addresses.map { names[$0] }, items: items,
                unread: items.count(where: \.isUnread), isArchived: false, isDeleting: deleting.conversations.contains(id)
            ))
        }

        inbox.add(commands, done: done, names: names)
        for index in inbox.conversations.indices {
            inbox.conversations[index].items.sort { $0.date < $1.date }
            if let archived = archivedAt[inbox.conversations[index].id], let last = inbox.conversations[index].last {
                // Anything new brings it back.
                inbox.conversations[index].isArchived = last.date.milliseconds <= archived
            }
        }
        inbox.conversations.sort { ($0.last?.date ?? .distantPast, $0.id) > ($1.last?.date ?? .distantPast, $1.id) }
        return inbox
    }

    /// Nobody will say how a command ended once the server has removed it.
    private static func settled(_ plain: PlainCommand, now: Date) -> PlainCommand {
        guard plain.command.state.isActive, plain.command.createdAt < now.addingTimeInterval(-commandKept).milliseconds else { return plain }
        var plain = plain
        plain.command.state = plain.command.state == .queued ? .expired : .uncertain
        return plain
    }

    private struct Deleting {
        var messages: Set<String> = []
        var conversations: Set<String> = []

        init(_ commands: [PlainCommand]) {
            for case let .delete(payload) in commands.filter({ $0.command.state.isActive }).map(\.content) {
                messages.formUnion(payload.messageIds ?? [])
                if let id = payload.conversationId { conversations.insert(id) }
            }
        }
    }

    private static func item(_ plain: PlainMessage, readUpTo: Int64, deleting: Deleting) -> ChatItem {
        let message = plain.message, incoming = message.direction == .incoming
        let code = incoming ? CodeCache.shared.code(id: message.id, body: plain.payload.body) : nil
        return ChatItem(
            id: message.id, conversationID: message.conversationId, date: Date(milliseconds: message.at),
            delivery: incoming ? nil : delivery(message.status), body: plain.payload.body, from: plain.payload.from,
            sim: plain.payload.sim, simID: plain.payload.simId, attachments: plain.payload.attachments ?? [], code: code,
            isUnread: incoming && !message.read && message.at > readUpTo, commandID: nil, originID: plain.payload.commandId,
            isDeleting: deleting.messages.contains(message.id) || deleting.conversations.contains(message.conversationId)
        )
    }

    private static func delivery(_ status: MessageStatus) -> Delivery {
        switch status {
        case .pending: .sending
        case .sent, .received: .sent
        case .delivered: .delivered
        case .failed: .failed(code: nil)
        }
    }

    private static func delivery(_ plain: PlainCommand) -> Delivery {
        if plain.isLocal, plain.command.state == .queued { return .waitingServer }
        return switch plain.command.state {
        case .queued: .waitingPhone
        case .accepted: .sending
        case .sent: .sent
        case .delivered: .delivered
        case .failed: .failed(code: plain.command.errorCode)
        case .expired: .expired
        case .uncertain: .uncertain
        }
    }

    /// Shows the texts being sent, until the phone's own record of them arrives.
    private mutating func add(_ commands: [PlainCommand], done: Set<String>, names: [String: String]) {
        for plain in commands {
            guard case let .send(payload) = plain.content, !done.contains(plain.command.id),
                  !(plain.command.messageId.map(done.contains) ?? false),
                  !(plain.command.state == .failed && plain.command.errorCode == "cancelled") else { continue }
            if payload.sim == 2 { hasTwoSIMs = true }
            let known = conversation(with: payload.addresses)?.id
            let id = known ?? "new:" + payload.addresses.sorted().joined(separator: ",")
            let item = ChatItem(
                id: plain.command.id, conversationID: id, date: Date(milliseconds: plain.command.createdAt), delivery: Self.delivery(plain),
                body: payload.body, from: nil, sim: payload.sim, simID: payload.simId, attachments: [], code: nil, isUnread: false,
                commandID: plain.command.id, originID: plain.command.id, isDeleting: false
            )
            if let index = conversations.firstIndex(where: { $0.id == id }) {
                conversations[index].items.append(item)
            } else {
                conversations.append(Conversation(
                    id: id, addresses: payload.addresses, names: payload.addresses.map { names[$0] }, items: [item],
                    unread: 0, isArchived: false, isDeleting: false
                ))
            }
        }
    }
}

/// The inbox is rebuilt on every change, but a text never changes: its code is looked for once.
private final class CodeCache: @unchecked Sendable {
    static let shared = CodeCache()
    private let lock = NSLock()
    private var codes: [String: (body: String, code: String?)] = [:]

    func code(id: String, body: String) -> String? {
        lock.withLock {
            if let known = codes[id], known.body == body { return known.code }
            let code = CodeDetector.find(body)
            codes[id] = (body, code)
            return code
        }
    }
}

import Foundation

extension SyncEngine: Messaging {
    public func send(to addresses: [String], body: String, sim: SIMChoice?) throws -> String {
        try enqueue(.send, SendPayload(addresses: addresses, body: body, sim: sim?.slot, simId: sim?.id))
    }

    public func markRead(conversation id: String) throws {
        guard let upTo = inbox.conversation(id)?.items.filter(\.isUnread).map(\.date.milliseconds).max() else { return }
        try updateState(id) { $0.readUpTo = max($0.readUpTo, upTo) }
        try enqueue(.markRead, MarkReadPayload(conversationId: id, upTo: upTo))
    }

    public func delete(conversation id: String) throws {
        guard let conversation = inbox.conversation(id) else { return }
        // Texts that never became messages exist only as commands.
        for item in conversation.items { if let command = item.commandID, item.delivery?.needsAttention == true { try forget(command) } }
        if conversation.items.contains(where: { $0.commandID == nil }) {
            try enqueue(.delete, DeletePayload(conversationId: id))
        } else {
            publish()
        }
    }

    public func delete(message id: String) throws { try enqueue(.delete, DeletePayload(messageIds: [id])) }

    public func setArchived(_ archived: Bool, conversation id: String) throws {
        let last = inbox.conversation(id)?.last?.date.milliseconds
        try updateState(id) { $0.archivedAt = archived ? last : nil }
        publish()
    }

    public func dismiss(command id: String) throws {
        try forget(id)
        publish()
    }

    public func cancel(command id: String) async throws {
        guard var command = commands[id]?.command, command.state == .queued else { return }
        if neverPosted.remove(id) != nil {
            command.state = .failed
            command.errorCode = "cancelled"
            try store.put(command, isLocal: false)
        } else {
            do {
                command = try await api.call("POST", "commands/\(id)/cancel")
            } catch APIError.server(404, _) {
                command.state = .failed
                command.errorCode = "cancelled"
            }
            try store.put(command, isLocal: false)
        }
        try reloadCommand(id)
        publish()
    }

    public func attachment(_ id: String) async throws -> Data {
        let (body, response) = try await api.raw("GET", "attachments/\(id)")
        guard let epoch = response.value(forHTTPHeaderField: "x-lintumi-epoch").flatMap(Int.init) else { throw APIError.badResponse }
        return try ring.openAttachment(body, id: id, epoch: epoch)
    }

    // MARK: - Handing over

    private func updateState(_ id: String, _ change: (inout RecordStore.LocalState) -> Void) throws {
        var state = states[id] ?? .init()
        change(&state)
        try store.put(state, conversation: id)
        states[id] = state
    }

    /// Stored before it is posted: a crash or no network loses nothing, and the same id is never done twice.
    @discardableResult
    private func enqueue(_ type: CommandType, _ payload: some Encodable) throws -> String {
        // Lower case: the id is part of what the envelope authenticates.
        let id = UUID().uuidString.lowercased()
        let created = now()
        let expiresAt = created.addingTimeInterval(Self.commandLife).milliseconds
        let envelope = try ring.seal(JSONEncoder().encode(payload), kind: .command(type, expiresAt: expiresAt), id: id)
        try store.put(Command(
            id: id, type: type, payload: envelope, state: .queued, errorCode: nil, messageId: nil,
            createdAt: created.milliseconds, expiresAt: expiresAt, deviceId: deviceID, seq: 0
        ), isLocal: true)
        neverPosted.insert(id)
        try reloadCommand(id)
        publish()
        kickFlush()
        return id
    }

    nonisolated func kickFlush() { Task { await self.flush() } }

    /// Posts what the server does not have, oldest first. Stops at the first sign of trouble with the network.
    func flush() async {
        guard !isFlushing else { return }
        isFlushing = true
        defer { isFlushing = false }
        do {
            while let next = try store.commands().first(where: { $0.isLocal && $0.command.state == .queued })?.command {
                try await post(next)
                publish()
            }
        } catch APIError.server(let status, _) where status == 429 || status >= 500 {
            Task {
                try? await Task.sleep(for: .seconds(10))
                await self.flush()
            }
        } catch {
            Self.log.info("commands wait for the connection")
        }
    }

    private func post(_ command: Command) async throws {
        struct Body: Encodable { let id: String; let type: CommandType; let payload: String; let expiresAt: Int64 }
        var command = command
        neverPosted.remove(command.id)
        if command.expiresAt <= now().milliseconds {
            command.state = .expired
        } else {
            do {
                command = try await api.call("POST", "commands", body: Body(
                    id: command.id, type: command.type, payload: command.payload, expiresAt: command.expiresAt
                ))
            } catch let APIError.server(status, code) where (400..<500).contains(status) && ![401, 408, 429].contains(status) {
                command.state = .failed
                command.errorCode = code
            }
        }
        try store.put(command, isLocal: false)
        try reloadCommand(command.id)
    }
}

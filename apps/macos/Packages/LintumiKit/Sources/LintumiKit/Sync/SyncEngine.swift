import Foundation
import os

/// Keeps this Mac in step with the account: listens for changes, reads them, and hands commands to the phone.
public actor SyncEngine {
    static let commandLife: TimeInterval = 24 * 3600
    static let log = Logger(subsystem: "com.lintumi.mac", category: "sync")

    public nonisolated let events: AsyncStream<SyncEvent>
    private let emit: AsyncStream<SyncEvent>.Continuation

    let api: APIClient
    let store: RecordStore
    let now: @Sendable () -> Date
    var ring: KeyRing
    let deviceID: String
    private let directory: URL?
    private let deviceKey: @Sendable () throws -> WrapOpener

    // Decrypted, in memory only.
    var messages: [String: PlainMessage] = [:]
    var people: [String: Person] = [:]
    var sims: [String: SIMPayload] = [:]
    var commands: [String: PlainCommand] = [:]
    var states: [String: RecordStore.LocalState] = [:]
    var tombstones: Set<String> = []
    private(set) var inbox = Inbox()

    /// Commands that were never on their way to the server, so they can be taken back without asking it.
    var neverPosted: Set<String> = []
    var isFlushing = false
    private var connection: Task<Void, any Error>?
    private var rest: Task<Void, Never>?
    private var failures = 0
    private var isWiped = false

    typealias WrapOpener = @Sendable (WrappedBundle, WrapContext) throws -> AccountBundle

    /// `directory` is where the encrypted records go; nil keeps them in memory.
    public init(
        account: Account, api: APIClient, directory: URL?, now: @escaping @Sendable () -> Date = { Date() }
    ) throws {
        (events, emit) = AsyncStream.makeStream()
        self.api = api
        self.directory = directory
        self.now = now
        ring = try KeyRing(account.bundle)
        deviceID = account.deviceID
        store = try RecordStore(directory: directory, deviceID: account.deviceID)
        deviceKey = { [account] in
            let key = try account.privateKey()
            return { try Wrap.open($0, device: key, context: $1) }
        }
    }

    // MARK: - Life

    /// Runs until the task is cancelled or the session ends.
    public func run() async {
        do { try reload() } catch { Self.log.error("cannot read the local records: \(String(describing: type(of: error)), privacy: .public)") }
        publish()
        while !Task.isCancelled {
            let connection = Task { try await self.listen() }
            self.connection = connection
            do {
                try await withTaskCancellationHandler { try await connection.value } onCancel: { connection.cancel() }
            } catch APIError.sessionEnded {
                await wipe()
                emit.yield(.ended)
                emit.finish()
                return
            } catch {
                Self.log.info("connection lost: \(String(describing: type(of: error)), privacy: .public)")
            }
            emit.yield(.connected(false))
            guard !Task.isCancelled else { break }
            failures += 1
            let rest = Task { [failures] in
                let seconds = min(60, pow(2, Double(min(failures, 7)) - 1)) * .random(in: 0.8...1.2)
                do { try await Task.sleep(for: .seconds(seconds)) } catch {}
            }
            self.rest = rest
            await withTaskCancellationHandler { await rest.value } onCancel: { rest.cancel() }
        }
        emit.finish()
    }

    /// The Mac woke up or changed networks: do not wait for the old connection to time out.
    public func reconnect() {
        failures = 0
        rest?.cancel()
        connection?.cancel()
    }

    /// Unlinks this Mac and forgets everything.
    public func unlink() async {
        _ = try? await api.raw("POST", "auth/logout")
        await wipe()
    }

    /// Once: later, what is stored can be of the next link.
    private func wipe() async {
        guard !isWiped else { return }
        isWiped = true
        messages = [:]
        people = [:]
        sims = [:]
        commands = [:]
        do { try await api.forget() } catch {
            Self.log.error("could not remove the account: \(String(describing: type(of: error)), privacy: .public)")
        }
        do { if let directory { try RecordStore.remove(directory: directory) } } catch {
            Self.log.error("could not remove the local data: \(String(describing: type(of: error)), privacy: .public)")
        }
    }

    private func listen() async throws {
        let stream = try await api.events()
        failures = 0
        emit.yield(.connected(true))
        try await checkEpoch()
        kickFlush()
        var parser = EventParser()
        for try await chunk in stream {
            for event in parser.push(chunk) { try await handle(event) }
        }
        try Task.checkCancellation()
    }

    private func handle(_ event: EventParser.Event) async throws {
        struct ChangeEvent: Decodable { let seq: Int64 }
        switch event.name {
        case "phone":
            emit.yield(.phone(try JSONDecoder().decode(PhoneStatus.self, from: Data(event.data.utf8))))
        case "change":
            let seq = try JSONDecoder().decode(ChangeEvent.self, from: Data(event.data.utf8)).seq
            // An event can be older than what was read already. The very first read always happens.
            if try seq > store.seq || !store.hasHistory { try await pull() }
            emit.yield(.synced(now()))
        default: break
        }
    }

    // MARK: - Reading

    func pull() async throws {
        let historyEnd = try store.historyEnd
        var askedForKeys = false
        var fresh: [String] = [], missed: [String] = []
        var hasMore = true
        while hasMore {
            let since = try store.seq
            let page: Changes = try await api.call("GET", "sync/changes", query: [
                URLQueryItem(name: "since", value: String(since)), URLQueryItem(name: "limit", value: "500"),
            ])
            guard !page.hasMore || page.seq > since else { throw APIError.badResponse }
            if !askedForKeys, needsKeys(page) {
                askedForKeys = true
                try await fetchKeys()
            }
            let new = try apply(page, historyEnd: historyEnd)
            fresh += new.fresh
            missed += new.missed
            hasMore = page.hasMore
            if hasMore { publish() }
        }
        if historyEnd == nil { try store.setHistoryEnd(now()) }
        publish()
        for id in fresh {
            guard let item = item(id), let conversation = inbox.conversation(item.conversationID) else { continue }
            let sender = item.from.flatMap { conversation.isGroup ? inbox.name(of: $0) ?? Addresses.format($0) : nil }
            emit.yield(.arrived(item, sender: sender ?? conversation.title))
        }
        let unread = missed.compactMap(item).filter(\.isUnread)
        if !unread.isEmpty { emit.yield(.missed(unread)) }
    }

    private func item(_ id: String) -> ChatItem? {
        messages[id].flatMap { plain in inbox.conversation(plain.message.conversationId)?.items.first { $0.id == id } }
    }

    /// Stores a page, all or nothing with its reading position. Returns the texts that just came in and the older ones that are news.
    private func apply(_ page: Changes, historyEnd: Int64?) throws -> (fresh: [String], missed: [String]) {
        try save(page)
        var fresh: [String] = [], missed: [String] = []
        for change in page.messages.values {
            switch change {
            case let .upsert(message):
                let isKnown = messages[message.id] != nil
                if PopupRule.isFresh(message, isKnown: isKnown, isHistory: historyEnd == nil, now: now()) {
                    fresh.append(message.id)
                } else if NewTextRule.isMissed(message, isKnown: isKnown, historyEnd: historyEnd) {
                    missed.append(message.id)
                }
                messages[message.id] = plain(message)
                tombstones.remove(message.id)
            case let .deleted(id):
                // The text it was sent from must not come back in its place.
                if let command = messages[id]?.payload.commandId { try forget(command) }
                messages[id] = nil
                tombstones.insert(id)
            }
        }
        for change in page.contacts.values {
            switch change {
            case let .upsert(contact): people[contact.id] = person(contact)
            case let .deleted(id): people[id] = nil
            }
        }
        for change in page.sims?.values ?? [] {
            switch change {
            case let .upsert(sim): sims[sim.id] = plain(sim)
            case let .deleted(id): sims[id] = nil
            }
        }
        for command in page.commands.values { try reloadCommand(command.id) }
        return (fresh, missed)
    }

    private func save(_ page: Changes) throws {
        try store.transaction {
            for change in page.messages.values {
                switch change {
                case let .upsert(message): try store.put(message)
                case let .deleted(id): try store.deleteMessage(id)
                }
            }
            for change in page.contacts.values {
                switch change {
                case let .upsert(contact): try store.put(contact)
                case let .deleted(id): try store.deleteContact(id)
                }
            }
            for change in page.sims?.values ?? [] {
                switch change {
                case let .upsert(sim): try store.put(sim)
                case let .deleted(id): try store.deleteSIM(id)
                }
            }
            for command in page.commands.values { try store.put(command, isLocal: false) }
            try store.setSeq(page.seq)
        }
    }

    func publish() {
        inbox = Inbox.build(
            messages: messages.values, people: Array(people.values), commands: commands.values.sorted { $0.command.createdAt < $1.command.createdAt },
            sims: sims, readUpTo: states.mapValues(\.readUpTo), archivedAt: states.compactMapValues(\.archivedAt), deletedIDs: tombstones, now: now()
        )
        emit.yield(.inbox(inbox))
    }

    // MARK: - Decryption

    /// Reads and opens everything again: at launch, and when a new key arrives.
    private func reload() throws {
        messages = try Dictionary(uniqueKeysWithValues: store.messages().compactMap { message in plain(message).map { (message.id, $0) } })
        people = try Dictionary(uniqueKeysWithValues: store.contacts().compactMap { contact in person(contact).map { (contact.id, $0) } })
        sims = try Dictionary(uniqueKeysWithValues: store.sims().compactMap { sim in plain(sim).map { (sim.id, $0) } })
        commands = try Dictionary(uniqueKeysWithValues: store.commands().compactMap { stored in plain(stored).map { (stored.command.id, $0) } })
        states = try store.localStates()
        tombstones = try store.tombstones()
    }

    func reloadCommand(_ id: String) throws { commands[id] = try store.commands(id: id).first.flatMap(plain) }

    func forget(_ command: String) throws {
        try store.dismissCommand(command)
        commands[command] = nil
    }

    private func plain(_ message: Message) -> PlainMessage? {
        decode(MessagePayload.self, message.payload, .message, message.id).map { PlainMessage(message: message, payload: $0) }
    }

    private func person(_ contact: Contact) -> Person? {
        decode(ContactPayload.self, contact.payload, .contact, contact.id).map { Person(name: $0.name, address: $0.address) }
    }

    private func plain(_ sim: SIMRecord) -> SIMPayload? { decode(SIMPayload.self, sim.payload, .sim, sim.id) }

    private func plain(_ stored: RecordStore.StoredCommand) -> PlainCommand? {
        guard !stored.isDismissed else { return nil }
        let command = stored.command, kind = EnvelopeKind.command(command.type, expiresAt: command.expiresAt)
        let content: PlainCommand.Content? = switch command.type {
        case .send: decode(SendPayload.self, command.payload, kind, command.id).map { .send($0) }
        case .delete: decode(DeletePayload.self, command.payload, kind, command.id).map { .delete($0) }
        case .markRead: .other
        }
        return content.map { PlainCommand(command: command, content: $0, isLocal: stored.isLocal) }
    }

    private func decode<Payload: Decodable>(_ type: Payload.Type, _ envelope: String, _ kind: EnvelopeKind, _ id: String) -> Payload? {
        do {
            return try JSONDecoder().decode(type, from: ring.open(envelope, kind: kind, id: id))
        } catch {
            Self.log.notice("cannot open \(id, privacy: .public)")
            return nil
        }
    }

    // MARK: - Keys

    private func needsKeys(_ page: Changes) -> Bool {
        var envelopes = page.commands.values.map(\.payload)
        for case let .upsert(message) in page.messages.values { envelopes.append(message.payload) }
        for case let .upsert(contact) in page.contacts.values { envelopes.append(contact.payload) }
        for case let .upsert(sim) in page.sims?.values ?? [] { envelopes.append(sim.payload) }
        return envelopes.contains { envelope in
            let parts = envelope.split(separator: ".")
            return parts.count == 4 && ring.bundle.keys[String(parts[1])] == nil
        }
    }

    /// After an unlink the phone changes the key. New texts must not use the old one, which the unlinked device has.
    private func checkEpoch() async throws {
        let answer: DevicesResponse = try await api.call("GET", "devices")
        if answer.epoch > ring.bundle.epoch { try await fetchKeys() }
    }

    private func fetchKeys() async throws {
        let key: DeviceKey
        do {
            key = try await api.call("GET", "keys/me")
        } catch APIError.server(404, _) {
            return Self.log.notice("no key for this Mac yet")
        }
        guard key.epoch > ring.bundle.epoch else { return }
        let next: KeyRing
        do {
            next = try open(key)
        } catch {
            Self.log.error("the new key was refused: \(String(describing: type(of: error)), privacy: .public)")
            emit.yield(.keyRefused(true))
            return
        }
        try await api.update(bundle: next.bundle)
        ring = next
        emit.yield(.keyRefused(false))
        try reload()
    }

    /// Throws for a bundle that cannot be opened, or that may not be the phone's.
    private func open(_ key: DeviceKey) throws -> KeyRing {
        let context = WrapContext.rotate(deviceID: deviceID, epoch: key.epoch)
        let bundle = try deviceKey()(WrappedBundle(publicKey: key.publicKey, wrapped: key.wrapped), context)
        guard bundle.epoch == key.epoch, bundle.continues(ring.bundle) else { throw CryptoError.untrustedBundle }
        return try KeyRing(bundle)
    }
}

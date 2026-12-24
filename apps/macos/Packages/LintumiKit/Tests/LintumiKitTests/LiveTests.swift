import CryptoKit
import Foundation
@testable import LintumiKit
import Testing

private let liveServer: URL? = ProcessInfo.processInfo.environment["LINTUMI_TEST_API"].flatMap(URL.init)
    .flatMap { ["localhost", "127.0.0.1"].contains($0.host()) ? $0 : nil }

/// The whole way against a real API, with a pretend phone and made-up data. Runs only with
/// `LINTUMI_TEST_API=http://localhost:3100 swift test --filter LiveTests`, and only on this machine.
@Suite(.enabled(if: liveServer != nil), .timeLimit(.minutes(1))) struct LiveTests {
    private struct Phone {
        let api: APIClient
        var bundle: AccountBundle
        private let password: String

        init(server: URL) async throws {
            password = UUID().uuidString
            let anonymous = APIClient(server: server, transport: URLSessionTransport(), store: MemoryAccounts(), account: nil)
            struct Register: Encodable { let email, password: String; let device: [String: String] }
            let session: Session = try await anonymous.call("POST", "auth/register", body: Register(
                email: "mac-test-\(UUID().uuidString.lowercased())@example.com", password: password,
                device: ["kind": "android", "name": "Test phone", "installId": UUID().uuidString]
            ), auth: false)
            func key() -> String { SymmetricKey(size: .bits256).withUnsafeBytes { Base64URL.encode(Data($0)) } }
            bundle = AccountBundle(epoch: 1, keys: ["1": key()], convKey: key())
            let account = Account(
                userID: session.user.id, email: session.user.email, deviceID: session.device.id, accessToken: session.accessToken,
                refreshToken: session.refreshToken, bundle: bundle, deviceKey: ""
            )
            api = APIClient(server: server, transport: URLSessionTransport(), store: MemoryAccounts(account), account: account)
        }

        mutating func rotate() {
            bundle.epoch += 1
            bundle.keys[String(bundle.epoch)] = SymmetricKey(size: .bits256).withUnsafeBytes { Base64URL.encode(Data($0)) }
        }

        func approve(_ link: PairingLink) async throws {
            let wrapped = try Wrap.seal(JSONEncoder().encode(bundle), for: link.publicKey, context: .pair(id: link.pairingID, secret: link.secret))
            try await api.raw("POST", "pairings/\(link.pairingID)/approve", body: wrapped)
        }

        func put(
            _ id: String, _ payload: MessagePayload, _ direction: Direction = .incoming, status: MessageStatus = .received, age: TimeInterval = 0
        ) async throws {
            struct Put: Encodable { let messages: [Message]; let deleted: [String] }
            let envelope = try KeyRing(bundle).seal(JSONEncoder().encode(payload), kind: .message, id: id)
            try await api.raw("PUT", "sync/messages", body: Put(messages: [Message(
                id: id, conversationId: "conversation", direction: direction, at: Date().addingTimeInterval(-age).milliseconds,
                read: false, status: status, payload: envelope, seq: 0
            )], deleted: []))
        }

        func pending() async throws -> [Command] {
            struct Answer: Decodable { let commands: [Command] }
            let answer: Answer = try await api.call("GET", "commands/pending")
            return answer.commands
        }

        func move(_ command: Command, _ state: CommandState, message: String? = nil) async throws {
            try await api.raw("POST", "commands/\(command.id)/state", body: ["state": state.rawValue].merging(message.map { ["messageId": $0] } ?? [:]) { $1 })
        }

        func deleteAccount() async throws { try await api.raw("DELETE", "me", body: ["password": password]) }
    }

    /// Reads events until one fits.
    private func wait<Value: Sendable>(_ events: inout AsyncStream<SyncEvent>.Iterator, _ pick: (SyncEvent) -> Value?) async throws -> Value {
        while let event = await events.next(isolation: nil) { if let value = pick(event) { return value } }
        throw CancellationError()
    }

    private func item(_ event: SyncEvent, _ fits: (ChatItem) -> Bool) -> ChatItem? {
        guard case let .inbox(inbox) = event else { return nil }
        return inbox.conversations.flatMap(\.items).first(where: fits)
    }

    private static func parse(_ text: String) -> PairingLink? {
        let items = URLComponents(string: text)?.queryItems ?? []
        func value(_ name: String) -> String? { items.first { $0.name == name }?.value }
        guard let id = value("id"), let key = value("k"), let secret = value("s").flatMap({ try? Base64URL.decode($0) }) else { return nil }
        return PairingLink(pairingID: id, publicKey: key, secret: secret)
    }

    /// Links the running app, sends it a code, then deletes the account. The text of the app's QR code comes in `LINTUMI_TEST_LINK`.
    @Test(.enabled(if: ProcessInfo.processInfo.environment["LINTUMI_TEST_LINK"] != nil)) func linkTheRunningApp() async throws {
        let link = try #require(ProcessInfo.processInfo.environment["LINTUMI_TEST_LINK"].flatMap(Self.parse))
        let phone = try await Phone(server: #require(liveServer)), bank = "40404"
        try await phone.put("old", MessagePayload(addresses: [bank], from: bank, body: "Your code: 111-222", sim: 1), age: 3600)
        try await phone.approve(link)
        try await Task.sleep(for: .seconds(8))
        try await phone.put("new", MessagePayload(addresses: [bank], from: bank, body: "Your code: 333-444", sim: 1))
        try await Task.sleep(for: .seconds(8))
        try await phone.deleteAccount()
    }

    @Test func linkReadSendRotateAndUnlink() async throws {
        let server = try #require(liveServer)
        var phone = try await Phone(server: server)
        let marina = "+15550100001"
        try await phone.put("old", MessagePayload(addresses: [marina], from: marina, body: "Your code: 111-222", sim: 1))

        let accounts = MemoryAccounts(), linker = Linker(server: server, transport: URLSessionTransport(), store: accounts)
        let offer = try await linker.offer(deviceName: "Test Mac")
        #expect(try await linker.claim(offer) == nil)
        try await phone.approve(offer.link)
        let account = try #require(try await linker.claim(offer))
        let api = APIClient(server: server, transport: URLSessionTransport(), store: accounts, account: account)
        let engine = try SyncEngine(account: account, api: api, accounts: accounts, directory: nil)
        let run = Task { await engine.run() }
        defer { run.cancel() }
        var events = engine.events.makeAsyncIterator()

        // History comes without a pop-up, then a new code has one.
        _ = try await wait(&events) { event in item(event) { $0.id == "old" } }
        _ = try await wait(&events) { if case .synced = $0 { true } else { nil } }
        try await phone.put("new", MessagePayload(addresses: [marina], from: marina, body: "Your code: 333-444", sim: 2))
        let arrived = try await wait(&events) { if case let .arrived(item, _) = $0 { item } else { nil } }
        #expect(arrived.code == "333444" && arrived.sim == 2)

        // A text goes through the phone.
        let id = try await engine.send(to: [marina], body: "On my way", sim: 1)
        _ = try await wait(&events) { event in item(event) { $0.id == id && $0.delivery == .waitingPhone } }
        let command = try #require(try await phone.pending().first)
        #expect(command.id == id)
        let plain = try KeyRing(phone.bundle).open(command.payload, kind: .command(.send, expiresAt: command.expiresAt), id: id)
        #expect(try JSONDecoder().decode(SendPayload.self, from: plain) == SendPayload(addresses: [marina], body: "On my way", sim: 1))
        try await phone.move(command, .accepted)
        _ = try await wait(&events) { event in item(event) { $0.id == id && $0.delivery == .sending } }
        try await phone.put("out", MessagePayload(addresses: [marina], from: nil, body: "On my way", sim: 1, commandId: id), .outgoing, status: .sent)
        try await phone.move(command, .sent, message: "out")
        _ = try await wait(&events) { event in item(event) { $0.id == "out" && $0.delivery == .sent } }
        #expect(await engine.inbox.conversations.flatMap(\.items).count == 3)

        // Taking a text back before the phone has it.
        let regret = try await engine.send(to: [marina], body: "Never mind", sim: nil)
        _ = try await wait(&events) { event in item(event) { $0.id == regret && $0.delivery == .waitingPhone } }
        try await engine.cancel(command: regret)
        #expect(await engine.inbox.conversations.flatMap(\.items).contains { $0.id == regret } == false)

        // The key changes, and the Mac follows.
        phone.rotate()
        struct Entry: Encodable { let deviceId, publicKey, wrapped: String }
        struct Rotate: Encodable { let epoch: Int; let entries: [Entry] }
        let wrapped = try Wrap.seal(JSONEncoder().encode(phone.bundle), for: offer.link.publicKey, context: .rotate(deviceID: account.deviceID, epoch: 2))
        try await phone.api.raw("POST", "keys/rotate", body: Rotate(
            epoch: 2, entries: [Entry(deviceId: account.deviceID, publicKey: wrapped.publicKey, wrapped: wrapped.wrapped)]
        ))
        try await phone.put("second-epoch", MessagePayload(addresses: [marina], from: marina, body: "Still here?", sim: 1))
        _ = try await wait(&events) { event in item(event) { $0.id == "second-epoch" } }
        #expect(accounts.load()?.bundle == phone.bundle)

        // Unlinking from the phone leaves nothing here.
        try await phone.api.raw("DELETE", "devices/\(account.deviceID)")
        _ = try await wait(&events) { if case .ended = $0 { true } else { nil } }
        #expect(accounts.load() == nil)
        try await phone.deleteAccount()
    }
}

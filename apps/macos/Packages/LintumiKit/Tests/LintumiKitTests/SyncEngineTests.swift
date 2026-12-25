import Foundation
@testable import LintumiKit
import Testing

extension SyncEngine {
    func holdPosting() { isFlushing = true }
    func isEmpty() throws -> Bool { try store.seq == 0 && !store.hasHistory && store.messages().isEmpty }
}

@Suite(.timeLimit(.minutes(1))) struct SyncEngineTests {
    private let url = URL(string: "http://localhost:1")!

    private func engine(
        _ server: FakeServer, directory: URL? = nil, account: Account? = nil, accounts: MemoryAccounts? = nil
    ) async throws -> SyncEngine {
        let account = try account ?? .test(), accounts = accounts ?? MemoryAccounts(account)
        await server.on("GET devices") { _ in (200, "{\"devices\":[],\"epoch\":1}") }
        let api = APIClient(server: url, transport: server, store: accounts, account: account, pause: { _ in })
        return try SyncEngine(account: account, api: api, directory: directory)
    }

    private func page(_ messages: [String], seq: Int, more: Bool = false) -> String {
        "{\"messages\":[\(messages.joined(separator: ","))],\"contacts\":[],\"commands\":[],\"seq\":\(seq),\"hasMore\":\(more)}"
    }

    private func message(_ id: String, _ body: String, account: Account, seq: Int, at: Date = Date()) throws -> String {
        let payload = try JSONEncoder().encode(MessagePayload(addresses: ["40404"], from: "40404", body: body, sim: 1))
        let envelope = try KeyRing(account.bundle).seal(payload, kind: .message, id: id)
        let message = Message(
            id: id, conversationId: "c", direction: .incoming, at: at.milliseconds, read: false, status: .received, payload: envelope, seq: Int64(seq)
        )
        return try #require(String(bytes: JSONEncoder().encode(message), encoding: .utf8))
    }

    @Test func historyIsSilentAndNewTextsArriveOnce() async throws {
        let server = FakeServer(), account = try Account.test()
        let first = try page([message("a", "Your code: 111-222", account: account, seq: 1)], seq: 1, more: true)
        let second = try page([message("b", "Your code: 333-444", account: account, seq: 2)], seq: 2)
        let third = try page([
            message("c", "Your code: 555-666", account: account, seq: 3), message("a", "Your code: 111-222", account: account, seq: 4),
        ], seq: 4)
        await server.on("GET sync/changes") { request in
            switch request.url?.query()?.contains("since=0") {
            case true: (200, first)
            default: (200, request.url?.query()?.contains("since=1") == true ? second : third)
            }
        }
        let engine = try await engine(server, account: account)
        let run = Task { await engine.run() }
        defer { run.cancel() }
        var arrived: [String] = [], phone: PhoneStatus?, synced = 0
        for await event in engine.events {
            if case let .arrived(item, _) = event { arrived.append(item.code ?? ""); break }
            if case let .phone(status) = event { phone = status }
            if case .synced = event {
                synced += 1
                if synced == 1 { await server.change(4) }
            }
        }
        #expect(arrived == ["555666"])
        #expect(phone?.online == false)
        #expect(await engine.inbox.conversations[0].items.count == 3)
    }

    @Test func aTextWaitsForTheServerAndKeepsItsID() async throws {
        let server = FakeServer(), engine = try await engine(server)
        let id = try await engine.send(to: ["40404"], body: "Yes", sim: nil)
        #expect(id == id.lowercased())
        #expect(await engine.inbox.conversations[0].last?.delivery == .waitingServer)
        await server.on("POST commands") { request in
            var body = try #require(JSONSerialization.jsonObject(with: request.httpBody ?? Data()) as? [String: Any])
            body.merge(["state": "queued", "createdAt": Date().milliseconds, "deviceId": "device", "seq": 7], uniquingKeysWith: { $1 })
            body["errorCode"] = NSNull()
            body["messageId"] = NSNull()
            return (201, String(bytes: try JSONSerialization.data(withJSONObject: body), encoding: .utf8) ?? "")
        }
        while await engine.isFlushing { try await Task.sleep(for: .milliseconds(5)) }
        await engine.flush()
        let item = await engine.inbox.conversations[0].last
        #expect(item?.id == id && item?.delivery == .waitingPhone)
    }

    @Test func aTextThatNeverLeftCanBeTakenBack() async throws {
        let engine = try await engine(FakeServer())
        await engine.holdPosting()
        let id = try await engine.send(to: ["40404"], body: "Yes", sim: nil)
        #expect(await engine.inbox.conversations.count == 1)
        try await engine.cancel(command: id)
        #expect(await engine.inbox.conversations.isEmpty)
    }

    @Test func nothingReadableIsWrittenToDisk() async throws {
        let directory = FileManager.default.temporaryDirectory.appending(path: "lintumi-tests-\(UUID().uuidString)")
        defer { try? RecordStore.remove(directory: directory) }
        let server = FakeServer(), account = try Account.test()
        let engine = try await engine(server, directory: directory, account: account)
        let secret = "unmistakable-words"
        let only = try page([message("a", secret, account: account, seq: 1)], seq: 1)
        await server.on("GET sync/changes") { _ in (200, only) }
        try await engine.pull()
        _ = try await engine.send(to: ["+15550100001"], body: secret, sim: SIMChoice(slot: 1))
        #expect(await engine.inbox.conversations.count == 2)
        for name in try FileManager.default.contentsOfDirectory(atPath: directory.path()) {
            let data = try Data(contentsOf: directory.appending(path: name))
            #expect(data.range(of: Data(secret.utf8)) == nil && data.range(of: Data("5550100001".utf8)) == nil, "\(name)")
        }
        // A second start reads it all back.
        let again = try await self.engine(FakeServer(), directory: directory, account: account)
        let run = Task { await again.run() }
        for await event in again.events { if case let .inbox(inbox) = event { #expect(inbox.conversations.count == 2); break } }
        run.cancel()
    }

    private func sim(_ id: String, _ json: String, account: Account, seq: Int) throws -> String {
        let envelope = try KeyRing(account.bundle).seal(Data(json.utf8), kind: .sim, id: id)
        return "{\"id\":\"\(id)\",\"payload\":\"\(envelope)\",\"seq\":\(seq)}"
    }

    @Test func theLinesOfThePhoneAreKept() async throws {
        let directory = FileManager.default.temporaryDirectory.appending(path: "lintumi-tests-\(UUID().uuidString)")
        defer { try? RecordStore.remove(directory: directory) }
        let server = FakeServer(), account = try Account.test(), engine = try await engine(server, directory: directory, account: account)
        let work = try sim("s1", #"{"slot":1,"label":"Work","carrier":null,"number":"+15550100009","color":"violet"}"#, account: account, seq: 1)
        let odd = try sim("s2", #"{"slot":2,"label":null,"carrier":"Example","number":null,"color":"plaid"}"#, account: account, seq: 2)
        let first = "{\"messages\":[],\"contacts\":[],\"sims\":[\(work),\(odd)],\"commands\":[],\"seq\":2,\"hasMore\":false}"
        await server.on("GET sync/changes") { _ in (200, first) }
        try await engine.pull()
        #expect(await engine.inbox.lines.map(\.name) == ["Work · 0009", "Example"])
        #expect(await engine.inbox.lines.map(\.color) == [.violet, .gray])

        let id = try await engine.send(to: ["40404"], body: "Yes", sim: SIMChoice(id: "s2", slot: 2))
        guard case let .send(payload) = await engine.commands[id]?.content else { return #expect(Bool(false), "not a text") }
        #expect(payload.sim == 2 && payload.simId == "s2")

        let deleted = "{\"messages\":[],\"contacts\":[],\"sims\":[{\"id\":\"s2\",\"deleted\":true,\"seq\":3}],\"commands\":[],\"seq\":3,\"hasMore\":false}"
        await server.on("GET sync/changes") { _ in (200, deleted) }
        try await engine.pull()
        #expect(await engine.inbox.lines.map(\.id) == ["s1"])
        #expect(try RecordStore(directory: directory, deviceID: account.deviceID).sims().map(\.id) == ["s1"])
        // A server up to 0.3.0 does not send the field.
        let without = page([], seq: 4)
        await server.on("GET sync/changes") { _ in (200, without) }
        try await engine.pull()
        #expect(await engine.inbox.lines.count == 1)
    }

    @Test func anUpdateFrom030ReadsAgainAndLosesNothing() throws {
        let directory = FileManager.default.temporaryDirectory.appending(path: "lintumi-tests-\(UUID().uuidString)")
        defer { try? RecordStore.remove(directory: directory) }
        let old = try RecordStore(directory: directory, deviceID: "device")
        try old.put(Message(id: "a", conversationId: "c", direction: .incoming, at: 5000, read: false, status: .received, payload: "x", seq: 9))
        try old.put(RecordStore.LocalState(readUpTo: 7, archivedAt: 8), conversation: "c")
        try old.setSeq(9)
        let file = try SQLite(path: directory.appending(path: "records.sqlite").path())
        try file.script("DROP TABLE sims; INSERT INTO meta VALUES ('history', 1)")

        let new = try RecordStore(directory: directory, deviceID: "device")
        #expect(try new.seq == 0 && new.historyEnd == 5000 && new.sims().isEmpty)
        #expect(try new.messages().map(\.id) == ["a"])
        #expect(try new.localStates() == ["c": RecordStore.LocalState(readUpTo: 7, archivedAt: 8)])
        try new.setSeq(12)
        #expect(try RecordStore(directory: directory, deviceID: "device").seq == 12)
    }

    /// What was on the screen stays there while it reads, and a text on its way is not lost.
    @Test func readingAgainAfterAnUpdateIsQuiet() async throws {
        let directory = FileManager.default.temporaryDirectory.appending(path: "lintumi-tests-\(UUID().uuidString)")
        defer { try? RecordStore.remove(directory: directory) }
        let server = FakeServer(), account = try Account.test(), old = try await engine(server, directory: directory, account: account)
        let texts = try (1...3).map { try message("m\($0)", "Hi", account: account, seq: $0) }
        let all = page(texts, seq: 3), one = page([texts[0]], seq: 1, more: true), rest = page(Array(texts[1...]), seq: 3)
        await server.on("GET sync/changes") { _ in (200, all) }
        try await old.pull()
        await old.holdPosting()
        let sent = try await old.send(to: ["40404"], body: "On my way", sim: nil)
        try SQLite(path: directory.appending(path: "records.sqlite").path()).script("DROP TABLE sims")

        await server.on("GET sync/changes") { request in (200, request.url?.query()?.contains("since=0") == true ? one : rest) }
        let new = try await engine(server, directory: directory, account: account)
        let run = Task { await new.run() }
        var seen: [[String]] = [], isQuiet = true
        for await event in new.events {
            switch event {
            case let .inbox(inbox): seen.append(inbox.conversations.flatMap(\.items).map(\.id).sorted())
            case .arrived, .missed: isQuiet = false
            default: break
            }
            // The second one ends after everything the first one had to say.
            if case .connected = event { for _ in 1...2 { try await new.pull() } }
            if seen.count == 4 { break }
        }
        run.cancel()
        #expect(isQuiet && seen.count == 4)
        #expect(seen.allSatisfy { $0 == ["m1", "m2", "m3", sent].sorted() })
        #expect(try RecordStore(directory: directory, deviceID: account.deviceID).seq == 3)
    }

    @Test func oldTextsAreOneSummaryAndHistoryIsNone() async throws {
        let server = FakeServer(), account = try Account.test(), start = Date(milliseconds: 1_800_000_000_000)
        await server.on("GET devices") { _ in (200, "{\"devices\":[],\"epoch\":1}") }
        let api = APIClient(server: url, transport: server, store: MemoryAccounts(account), account: account, pause: { _ in })
        let engine = try SyncEngine(account: account, api: api, directory: nil, now: { start })
        let empty = page([], seq: 1)
        await server.on("GET sync/changes") { _ in (200, empty) }
        try await engine.pull()
        // The phone goes on with its history after an empty first read.
        let next = try page([
            message("old", "Hi", account: account, seq: 2, at: start - 9000),
            message("m1", "Hi", account: account, seq: 3, at: start + 300), message("m2", "Hi", account: account, seq: 4, at: start + 400),
            message("new", "Hi", account: account, seq: 5, at: start + 5),
        ], seq: 5)
        await server.on("GET sync/changes") { _ in (200, next) }
        // Twice more: what is known is not news.
        for _ in 1...3 { try await engine.pull() }
        var arrived: [String] = [], missed: [[String]] = [], inboxes = 0
        for await event in engine.events {
            if case .inbox = event { inboxes += 1 }
            if case let .arrived(item, _) = event { arrived.append(item.id) }
            if case let .missed(items) = event { missed.append(items.map(\.id)) }
            if inboxes == 4 { break }
        }
        #expect(arrived == ["new"] && missed == [["m1", "m2"]])
    }

    /// 200: the refresh worked. 409: somebody else may have stored the new session.
    @Test(arguments: [200, 409]) func aRefreshThatEndsAfterAnUnlinkChangesNothing(status: Int) async throws {
        let server = FakeServer(), accounts = try MemoryAccounts(.test())
        var next = try Account.test()
        next.refreshToken = "next link"
        await server.on("POST auth/logout") { _ in (204, "") }
        await server.on("GET sync/changes") { _ in (401, errorJSON("token_expired")) }
        await server.on("POST auth/refresh") { [next] _ in
            while accounts.load() != nil { try await Task.sleep(for: .milliseconds(5)) }
            accounts.save(next)
            return status == 200 ? (200, sessionJSON("a2", "r2")) : (409, errorJSON("refresh_conflict"))
        }
        let engine = try await engine(server, accounts: accounts)
        let pull = Task { try await engine.pull() }
        while await !server.log.contains("POST auth/refresh") { try await Task.sleep(for: .milliseconds(5)) }
        await engine.unlink()
        _ = await pull.result
        #expect(accounts.load()?.refreshToken == "next link")
        #expect(await engine.api.current == nil)
    }

    @Test func recordsThatCouldNotBeDeletedAreNotTheNextLinks() async throws {
        let directory = FileManager.default.temporaryDirectory.appending(path: "lintumi-tests-\(UUID().uuidString)"), path = directory.path()
        defer { try? RecordStore.remove(directory: directory) }
        let server = FakeServer(), account = try Account.test(), old = try await engine(server, directory: directory, account: account)
        let only = try page([message("a", "Hi", account: account, seq: 9)], seq: 9)
        await server.on("GET sync/changes") { _ in (200, only) }
        try await old.pull()
        // Nothing can be deleted from a folder that is read only.
        try FileManager.default.setAttributes([.posixPermissions: 0o500], ofItemAtPath: path)
        await old.unlink()
        try FileManager.default.setAttributes([.posixPermissions: 0o700], ofItemAtPath: path)
        #expect(FileManager.default.fileExists(atPath: directory.appending(path: "records.sqlite").path()))

        var next = account
        next.deviceID = "next device"
        #expect(try await engine(FakeServer(), directory: directory, account: next).isEmpty())
    }

    @Test func recordsFromBeforeOwnersAreKept() throws {
        let directory = FileManager.default.temporaryDirectory.appending(path: "lintumi-tests-\(UUID().uuidString)")
        defer { try? RecordStore.remove(directory: directory) }
        try RecordStore(directory: directory, deviceID: "device").setSeq(9)
        try SQLite(path: directory.appending(path: "records.sqlite").path()).script("DROP TABLE owner")
        #expect(try RecordStore(directory: directory, deviceID: "device").seq == 9)
        #expect(try RecordStore(directory: directory, deviceID: "next device").seq == 0)
    }

    /// Answers `GET keys/me` with this bundle, wrapped for the account's Mac as the phone does.
    private func rotate(_ server: FakeServer, _ account: Account, to json: Data, epoch: Int = 2) async throws {
        let wrapped = try Wrap.seal(
            json, for: Base64URL.encode(account.privateKey().publicKey.x963Representation), context: .rotate(deviceID: account.deviceID, epoch: epoch)
        )
        let answer = "{\"epoch\":\(epoch),\"publicKey\":\"\(wrapped.publicKey)\",\"wrapped\":\"\(wrapped.wrapped)\"}"
        await server.on("GET keys/me") { _ in (200, answer) }
    }

    private func refusals(_ engine: SyncEngine) async -> Bool? {
        for await event in engine.events { if case let .keyRefused(value) = event { return value } }
        return nil
    }

    enum Forgery: CaseIterable { case otherKeys, missingOldKey, otherConvKey, notABundle, forAnotherDevice }

    @Test(arguments: Forgery.allCases) func aForgedKeyIsRefusedAndSaysSo(_ forgery: Forgery) async throws {
        let server = FakeServer(), account = try Account.test(), made = Base64URL.encode(Data(count: 32))
        var forged = account.bundle
        forged.epoch = 2
        forged.keys["2"] = made
        switch forgery {
        case .otherKeys: forged.keys["1"] = made
        case .missingOldKey: forged.keys["1"] = nil
        case .otherConvKey: forged.convKey = made
        case .notABundle, .forAnotherDevice: break
        }
        let json = try forgery == .notABundle ? Data("{}".utf8) : JSONEncoder().encode(forged)
        try await rotate(server, forgery == .forAnotherDevice ? .test() : account, to: json)
        var other = account
        other.bundle = forged
        let odd = try page([message("a", "Hi", account: other, seq: 1)], seq: 1)
        await server.on("GET sync/changes") { _ in (200, odd) }
        let engine = try await engine(server, account: account)
        try await engine.pull()
        #expect(await engine.ring.bundle == account.bundle)
        #expect(await engine.inbox.conversations.isEmpty)
        #expect(await refusals(engine) == true)
    }

    @Test func aGoodKeyAfterARefusedOneClearsTheNotice() async throws {
        let server = FakeServer(), account = try Account.test(), made = Base64URL.encode(Data(count: 32))
        var good = account
        good.bundle.epoch = 2
        good.bundle.keys["2"] = made
        var forged = good.bundle
        forged.convKey = made
        let first = try page([message("a", "Hi", account: good, seq: 1)], seq: 1)
        await server.on("GET sync/changes") { _ in (200, first) }
        let engine = try await engine(server, account: account)
        try await rotate(server, account, to: JSONEncoder().encode(forged))
        try await engine.pull()
        #expect(await refusals(engine) == true)
        try await rotate(server, account, to: JSONEncoder().encode(good.bundle))
        try await engine.pull()
        #expect(await refusals(engine) == false)
        #expect(await engine.ring.bundle == good.bundle)
        #expect(await engine.inbox.conversations.count == 1)
    }
}

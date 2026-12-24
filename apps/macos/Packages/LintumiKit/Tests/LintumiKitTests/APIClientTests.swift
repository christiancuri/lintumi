import Foundation
@testable import LintumiKit
import Testing

@Suite struct APIClientTests {
    private struct Empty: Decodable {}
    private let url = URL(string: "http://localhost:1")!

    private func client(_ server: FakeServer, _ accounts: MemoryAccounts, waits: Waits = .init()) -> APIClient {
        APIClient(server: url, transport: server, store: accounts, account: accounts.load(), pause: { await waits.add($0) })
    }

    actor Waits {
        private(set) var all: [Duration] = []
        func add(_ duration: Duration) { all.append(duration) }
    }

    /// Accepts only the newest access token.
    private func guarded(_ server: FakeServer, _ token: String) async {
        await server.on("GET me") { request in
            request.value(forHTTPHeaderField: "authorization") == "Bearer \(token)" ? (200, "{}") : (401, errorJSON("token_expired"))
        }
    }

    @Test func refreshesOnceForManyCallsAndStoresFirst() async throws {
        let server = FakeServer(), accounts = try MemoryAccounts(.test())
        await guarded(server, "a2")
        await server.on("POST auth/refresh") { _ in
            try await Task.sleep(for: .milliseconds(30))
            return (200, sessionJSON("a2", "r2"))
        }
        let api = client(server, accounts)
        try await withThrowingTaskGroup(of: Void.self) { group in
            for _ in 0..<5 { group.addTask { let _: Empty = try await api.call("GET", "me") } }
            try await group.waitForAll()
        }
        #expect(await server.log.count { $0 == "POST auth/refresh" } == 1)
        #expect(accounts.load()?.refreshToken == "r2")
        #expect(accounts.saves == 1)
    }

    @Test func aLostAnswerIsAskedAgainAfterTenSeconds() async throws {
        let server = FakeServer(), accounts = try MemoryAccounts(.test()), waits = Waits()
        await guarded(server, "a2")
        await server.on("POST auth/refresh") { _ in
            await waits.all.isEmpty ? (409, errorJSON("refresh_conflict")) : (200, sessionJSON("a2", "r2"))
        }
        let _: Empty = try await client(server, accounts, waits: waits).call("GET", "me")
        #expect(await waits.all == [.seconds(10)])
    }

    @Test func aSessionStoredByAnotherIsUsedAtOnce() async throws {
        let server = FakeServer(), accounts = try MemoryAccounts(.test()), waits = Waits()
        await guarded(server, "a2")
        await server.on("POST auth/refresh") { _ in
            var other = try Account.test()
            (other.accessToken, other.refreshToken) = ("a2", "r2")
            accounts.save(other)
            return (409, errorJSON("refresh_conflict"))
        }
        let _: Empty = try await client(server, accounts, waits: waits).call("GET", "me")
        #expect(await waits.all.isEmpty)
    }

    @Test func aLostClaimAnswerAsksForANewCode() async throws {
        let server = FakeServer()
        await server.on("POST pairings") { _ in (201, #"{"id":"p1","pollToken":"t","expiresAt":9999999999999}"#) }
        await server.on("POST pairings/p1/claim") { _ in (409, errorJSON("pairing_used")) }
        let url = try #require(URL(string: "http://localhost"))
        let linker = Linker(server: url, transport: server, store: MemoryAccounts())
        let offer = try await linker.offer(deviceName: "Mac")
        await #expect(throws: Linker.CodeSpent.self) { _ = try await linker.claim(offer) }
    }

    @Test(arguments: ["session_revoked", "unauthorized"])
    func aRevokedSessionEnds(code: String) async throws {
        let server = FakeServer(), accounts = try MemoryAccounts(.test())
        await server.on("GET me") { _ in (401, errorJSON(code)) }
        await #expect(throws: APIError.sessionEnded) { let _: Empty = try await client(server, accounts).call("GET", "me") }
    }

    @Test func onlyTheServerCanEndASession() async throws {
        let server = FakeServer(), accounts = try MemoryAccounts(.test())
        await server.on("GET me") { _ in (401, errorJSON("token_expired")) }
        await server.on("POST auth/refresh") { _ in (502, "<html>") }
        await #expect(throws: APIError.server(status: 502, code: "unknown")) {
            let _: Empty = try await client(server, accounts).call("GET", "me")
        }
        await server.on("POST auth/refresh") { _ in (401, errorJSON("invalid_refresh_token")) }
        await #expect(throws: APIError.sessionEnded) { let _: Empty = try await client(server, accounts).call("GET", "me") }
    }

    @Test func parsesEventsInAnyPieces() {
        var parser = EventParser()
        #expect(parser.push(Data(": ping\n\nevent: cha".utf8)).isEmpty)
        #expect(parser.push(Data("nge\ndata: {\"seq\":4}\n".utf8)).isEmpty)
        #expect(parser.push(Data("\nevent: phone\r\ndata:x\r\n\r\n".utf8)) == [
            .init(name: "change", data: "{\"seq\":4}"), .init(name: "phone", data: "x"),
        ])
    }

    @Test func changesSkipWhatTheyCannotRead() throws {
        let json = """
        {"messages":[{"id":"a","deleted":true,"seq":1},{"id":"b","direction":"sideways"}],"contacts":[{"id":"c","payload":"p","seq":2}],
        "commands":[],"seq":2,"hasMore":false}
        """
        let changes = try JSONDecoder().decode(Changes.self, from: Data(json.utf8))
        #expect(changes.messages.values.count == 1 && changes.contacts.values.count == 1)
    }
}

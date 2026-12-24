import CryptoKit
import Foundation
@testable import LintumiKit

final class MemoryAccounts: AccountStore, @unchecked Sendable {
    private let lock = NSLock()
    private var value: Account?
    private(set) var saves = 0
    init(_ value: Account? = nil) { self.value = value }
    func load() -> Account? { lock.withLock { value } }
    func save(_ account: Account) { lock.withLock { value = account; saves += 1 } }
    func delete() { lock.withLock { value = nil } }
}

/// Answers requests with closures, by "METHOD path".
actor FakeServer: Transport {
    typealias Answer = @Sendable (URLRequest) async throws -> (Int, String)
    private var routes: [String: Answer] = [:]
    private(set) var log: [String] = []
    private var stream: AsyncThrowingStream<Data, any Error>.Continuation?

    func on(_ route: String, _ answer: @escaping Answer) { routes[route] = answer }

    func data(for request: URLRequest) async throws -> (Data, HTTPURLResponse) {
        let route = "\(request.httpMethod ?? "GET") \(request.url?.path().replacingOccurrences(of: "/api/v1/", with: "") ?? "")"
        log.append(route)
        guard let answer = routes[route] else { throw URLError(.notConnectedToInternet) }
        let (status, body) = try await answer(request)
        return (Data(body.utf8), response(request, status))
    }

    func stream(for request: URLRequest) async throws -> (AsyncThrowingStream<Data, any Error>, HTTPURLResponse) {
        let (stream, continuation) = AsyncThrowingStream<Data, any Error>.makeStream()
        self.stream = continuation
        continuation.yield(Data("event: phone\ndata: {\"online\":false,\"lastSeenAt\":1}\n\nevent: change\ndata: {\"seq\":0}\n\n".utf8))
        return (stream, response(request, 200))
    }

    func change(_ seq: Int) { stream?.yield(Data("event: change\ndata: {\"seq\":\(seq)}\n\n".utf8)) }

    private func response(_ request: URLRequest, _ status: Int) -> HTTPURLResponse {
        guard let url = request.url, let response = HTTPURLResponse(url: url, statusCode: status, httpVersion: nil, headerFields: nil) else {
            preconditionFailure("bad request")
        }
        return response
    }
}

extension Account {
    static func test(epoch: Int = 1) throws -> Account {
        var bundle = try Vectors.load().bundle
        if epoch == 1 {
            bundle.epoch = 1
            bundle.keys["2"] = nil
        }
        return Account(
            userID: "u", email: "test@example.com", deviceID: "device", accessToken: "a1", refreshToken: "r1", bundle: bundle,
            deviceKey: Base64URL.encode(P256.KeyAgreement.PrivateKey().rawRepresentation)
        )
    }
}

func sessionJSON(_ access: String, _ refresh: String) -> String {
    """
    {"accessToken":"\(access)","refreshToken":"\(refresh)","user":{"id":"u","email":"test@example.com"},
    "device":{"id":"device","kind":"macos","name":"Mac","createdAt":1,"lastSeenAt":1,"current":true,"pushEnabled":false}}
    """
}

func errorJSON(_ code: String) -> String { "{\"error\":{\"code\":\"\(code)\"}}" }

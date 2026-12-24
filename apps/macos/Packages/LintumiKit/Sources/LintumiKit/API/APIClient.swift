import Foundation

public enum APIError: Error, Equatable {
    /// The server answered with a code of the contract.
    case server(status: Int, code: String)
    /// This Mac is no longer linked. Nothing but linking again helps.
    case sessionEnded
    case badResponse
}

/// Talks to the API with the Mac's session. One refresh at a time, always stored before it is used.
public actor APIClient {
    private let base: URL
    private let transport: any Transport
    private let store: any AccountStore
    private let pause: @Sendable (Duration) async throws -> Void
    private var account: Account?
    private var refreshing: Task<Void, any Error>?

    public init(
        server: URL, transport: any Transport, store: any AccountStore, account: Account?,
        pause: @escaping @Sendable (Duration) async throws -> Void = { try await Task.sleep(for: $0) }
    ) {
        base = server.appending(path: "api/v1")
        self.transport = transport
        self.store = store
        self.account = account
        self.pause = pause
    }

    var current: Account? { account }

    func update(bundle: AccountBundle) throws {
        guard var next = account else { throw APIError.sessionEnded }
        next.bundle = bundle
        try store.save(next)
        account = next
    }

    /// Deletes the account. Whatever still comes back from the network finds none, and stores nothing.
    func forget() throws {
        account = nil
        try store.delete()
    }

    // MARK: - Calls

    func call<Answer: Decodable & Sendable>(
        _ method: String, _ path: String, query: [URLQueryItem] = [], body: (any Encodable & Sendable)? = nil,
        auth: Bool = true, as type: Answer.Type = Answer.self
    ) async throws -> Answer {
        let (data, _) = try await raw(method, path, query: query, body: body, auth: auth)
        return try JSONDecoder().decode(Answer.self, from: data)
    }

    @discardableResult
    func raw(
        _ method: String, _ path: String, query: [URLQueryItem] = [], body: (any Encodable & Sendable)? = nil, auth: Bool = true
    ) async throws -> (Data, HTTPURLResponse) {
        var request = URLRequest(url: base.appending(path: path).appending(queryItems: query))
        request.httpMethod = method
        if let body {
            request.httpBody = try JSONEncoder().encode(body)
            request.setValue("application/json", forHTTPHeaderField: "content-type")
        }
        let prepared = request
        return try await authorized(prepared, auth: auth) { [transport] in
            let (data, response) = try await transport.data(for: $0)
            return ((data, response), response, data)
        }
    }

    /// Opens the event stream. The server pings every 20 seconds: silence for longer means that it is gone.
    func events() async throws -> AsyncThrowingStream<Data, any Error> {
        var request = URLRequest(url: base.appending(path: "events"), timeoutInterval: 50)
        request.setValue("text/event-stream", forHTTPHeaderField: "accept")
        let prepared = request
        return try await authorized(prepared, auth: true) { [transport] in
            let (stream, response) = try await transport.stream(for: $0)
            guard response.statusCode != 200 else { return (stream, response, Data()) }
            var body = Data()
            for try await chunk in stream { body.append(chunk) }
            return (stream, response, body)
        }
    }

    private func authorized<Answer: Sendable>(
        _ request: URLRequest, auth: Bool,
        send: @Sendable (URLRequest) async throws -> (Answer, HTTPURLResponse, Data)
    ) async throws -> Answer {
        for attempt in 0... {
            var request = request
            var used: String?
            if auth {
                guard let account else { throw APIError.sessionEnded }
                used = account.accessToken
                request.setValue("Bearer \(account.accessToken)", forHTTPHeaderField: "authorization")
            }
            let (answer, response, body) = try await send(request)
            if (200..<300).contains(response.statusCode) { return answer }
            let error = Self.error(response.statusCode, body)
            guard auth, response.statusCode == 401 else { throw error }
            switch error {
            case .server(_, "unauthorized"), .server(_, "session_revoked"): throw APIError.sessionEnded
            default: break
            }
            guard attempt == 0 else { throw error }
            if account?.accessToken == used { try await refresh() }
        }
        throw APIError.badResponse
    }

    private static func error(_ status: Int, _ body: Data) -> APIError {
        struct Body: Decodable { struct Inner: Decodable { let code: String }; let error: Inner }
        // Only the API's own codes count: a proxy's 401 page must not unlink the Mac.
        return .server(status: status, code: (try? JSONDecoder().decode(Body.self, from: body))?.error.code ?? "unknown")
    }

    // MARK: - Refresh

    private func refresh() async throws {
        if let refreshing { return try await refreshing.value }
        let task = Task { try await self.swapToken() }
        refreshing = task
        defer { refreshing = nil }
        try await task.value
    }

    private func swapToken() async throws {
        for attempt in 0..<4 {
            guard let token = account?.refreshToken else { throw APIError.sessionEnded }
            do {
                let session: Session = try await call("POST", "auth/refresh", body: ["refreshToken": token], auth: false)
                guard var next = account else { throw APIError.sessionEnded }
                next.accessToken = session.accessToken
                next.refreshToken = session.refreshToken
                // Stored first: until the new session is used, the old token still works.
                try store.save(next)
                account = next
                return
            } catch APIError.server(409, _) where attempt < 3 {
                // Somebody else may have stored the new session. If not, its answer got lost, and the server takes the
                // same token again after 10 seconds.
                if account != nil, let stored = try store.load(), stored.refreshToken != token {
                    account = stored
                    return
                }
                try await pause(.seconds(10))
            } catch APIError.server(401, "invalid_refresh_token") {
                throw APIError.sessionEnded
            }
        }
    }
}

import Foundation

/// The network, so tests can stand in for the server.
public protocol Transport: Sendable {
    func data(for request: URLRequest) async throws -> (Data, HTTPURLResponse)
    /// The body as it arrives. Ends when the server closes it.
    func stream(for request: URLRequest) async throws -> (AsyncThrowingStream<Data, any Error>, HTTPURLResponse)
}

public struct URLSessionTransport: Transport {
    private let session: URLSession

    public init() {
        let configuration = URLSessionConfiguration.ephemeral
        configuration.timeoutIntervalForRequest = 30
        configuration.timeoutIntervalForResource = 7 * 24 * 3600
        configuration.requestCachePolicy = .reloadIgnoringLocalCacheData
        session = URLSession(configuration: configuration)
    }

    public func data(for request: URLRequest) async throws -> (Data, HTTPURLResponse) {
        let (data, response) = try await session.data(for: request)
        guard let http = response as? HTTPURLResponse else { throw URLError(.badServerResponse) }
        return (data, http)
    }

    public func stream(for request: URLRequest) async throws -> (AsyncThrowingStream<Data, any Error>, HTTPURLResponse) {
        let (bytes, response) = try await session.bytes(for: request)
        guard let http = response as? HTTPURLResponse else { throw URLError(.badServerResponse) }
        let stream = AsyncThrowingStream<Data, any Error> { continuation in
            let task = Task {
                do {
                    // Whole lines: cheap enough, and an event always ends with one.
                    var line = Data()
                    for try await byte in bytes {
                        line.append(byte)
                        if byte == 0x0A {
                            continuation.yield(line)
                            line.removeAll(keepingCapacity: true)
                        }
                    }
                    if !line.isEmpty { continuation.yield(line) }
                    continuation.finish()
                } catch {
                    continuation.finish(throwing: error)
                }
            }
            continuation.onTermination = { _ in task.cancel() }
        }
        return (stream, http)
    }
}

/// Reads `text/event-stream`. `URLSession`'s own `lines` drops the empty ones, which are what ends an event.
struct EventParser {
    struct Event: Equatable { var name: String; var data: String }

    private var buffer = Data()
    private var name = ""
    private var lines: [String] = []

    mutating func push(_ chunk: Data) -> [Event] {
        buffer.append(chunk)
        var events: [Event] = []
        while let end = buffer.firstIndex(of: 0x0A) {
            var line = String(bytes: buffer[buffer.startIndex..<end], encoding: .utf8) ?? ""
            buffer = Data(buffer[buffer.index(after: end)...])
            if line.hasSuffix("\r") { line.removeLast() }
            if let event = read(line) { events.append(event) }
        }
        return events
    }

    private mutating func read(_ line: String) -> Event? {
        if line.isEmpty {
            defer { name = ""; lines = [] }
            return lines.isEmpty ? nil : Event(name: name, data: lines.joined(separator: "\n"))
        }
        guard !line.hasPrefix(":") else { return nil }
        let parts = line.split(separator: ":", maxSplits: 1, omittingEmptySubsequences: false)
        var value = parts.count > 1 ? String(parts[1]) : ""
        if value.hasPrefix(" ") { value.removeFirst() }
        switch parts[0] {
        case "event": name = value
        case "data": lines.append(value)
        default: break
        }
        return nil
    }
}

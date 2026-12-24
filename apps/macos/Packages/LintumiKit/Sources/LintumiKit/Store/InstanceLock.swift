import Darwin
import Foundation

/// An exclusive lock on a file, held until it is released or the process exits. Two copies of the app
/// would refresh the same session, which the server takes for a stolen token.
public final class InstanceLock: Sendable {
    private let descriptor: Int32

    /// `nil` when another process holds it.
    public init?(url: URL) {
        try? FileManager.default.createDirectory(
            at: url.deletingLastPathComponent(), withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700]
        )
        let descriptor = open(url.path(percentEncoded: false), O_RDWR | O_CREAT | O_CLOEXEC, 0o600)
        guard descriptor >= 0 else { return nil }
        guard flock(descriptor, LOCK_EX | LOCK_NB) == 0 else {
            close(descriptor)
            return nil
        }
        self.descriptor = descriptor
    }

    deinit { close(descriptor) }
}

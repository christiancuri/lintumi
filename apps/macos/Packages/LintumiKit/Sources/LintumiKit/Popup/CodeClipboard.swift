import AppKit

/// Puts a code on the clipboard, marked so that clipboard managers do not keep it, and clears it later
/// if nothing else was copied.
@MainActor
public final class CodeClipboard {
    private static let concealed = NSPasteboard.PasteboardType("org.nspasteboard.ConcealedType")
    private static let transient = NSPasteboard.PasteboardType("org.nspasteboard.TransientType")

    private let board: NSPasteboard
    private var pending: (count: Int, task: Task<Void, Never>)?

    public init(board: NSPasteboard = .general) { self.board = board }

    public func copy(_ code: String, clearAfter delay: Duration? = .seconds(90)) {
        pending?.task.cancel()
        pending = nil
        // Stays on this Mac: Universal Clipboard would carry it to other devices.
        board.prepareForNewContents(with: .currentHostOnly)
        board.setString(code, forType: .string)
        board.setString("", forType: Self.concealed)
        board.setString("", forType: Self.transient)
        guard let delay else { return }
        let count = board.changeCount
        pending = (count, Task { [weak self] in
            try? await Task.sleep(for: delay)
            guard !Task.isCancelled else { return }
            self?.clearNow()
        })
    }

    /// Also for when the app quits before the time is up.
    public func clearNow() {
        guard let pending else { return }
        pending.task.cancel()
        self.pending = nil
        if board.changeCount == pending.count { board.clearContents() }
    }
}

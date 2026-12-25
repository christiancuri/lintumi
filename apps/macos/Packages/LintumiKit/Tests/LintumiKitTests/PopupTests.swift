import AppKit
import Foundation
@testable import LintumiKit
import Testing

@Suite struct PopupTests {
    private let now = Date(timeIntervalSince1970: 1_800_000_000)

    private func message(_ age: TimeInterval, read: Bool = false, direction: Direction = .incoming) -> Message {
        Message(
            id: "m", conversationId: "c", direction: direction, at: now.addingTimeInterval(-age).milliseconds, read: read,
            status: .received, payload: "", seq: 1
        )
    }

    @Test func onlyTextsThatJustCameIn() {
        func fresh(_ message: Message, known: Bool = false, history: Bool = false) -> Bool {
            PopupRule.isFresh(message, isKnown: known, isHistory: history, now: now)
        }
        #expect(fresh(message(5)))
        #expect(fresh(message(-20)), "the phone's clock may run ahead")
        #expect(!fresh(message(121)))
        #expect(!fresh(message(-300)))
        #expect(!fresh(message(5, read: true)))
        #expect(!fresh(message(5, direction: .outgoing)))
        #expect(!fresh(message(5), known: true))
        #expect(!fresh(message(5), history: true))
    }

    @Test func thePointerStopsTheClock() {
        var clock = PopupClock(duration: 9, now: now)
        #expect(clock.remaining(now: now + 4) == 5)
        clock.pause(now: now + 4)
        #expect(clock.isPaused && clock.remaining(now: now + 60) == 5)
        clock.resume(now: now + 60)
        #expect(clock.remaining(now: now + 62) == 3)
        clock.pause(now: now + 64.5)
        clock.resume(now: now + 70)
        #expect(clock.remaining(now: now + 70) == 2, "time to read on")
    }

    @Test func onlyOfferedTimesCount() {
        #expect(PopupClock.seconds(30) == 30)
        #expect(PopupClock.seconds(7) == 10 && PopupClock.seconds(nil) == 10)
    }

    @Test func placement() {
        let frame = CGRect(x: 1440, y: 70, width: 1440, height: 805), size = CGSize(width: 360, height: 76)
        func origin(_ position: PopupPosition) -> CGPoint { PopupPlacement.origin(in: frame, size: size, position: position) }
        #expect(origin(.bottomCenter) == CGPoint(x: 1980, y: 110))
        #expect(origin(.bottomRight) == CGPoint(x: 2504, y: 110))
        #expect(origin(.topCenter) == CGPoint(x: 1980, y: 759))
        #expect(origin(.topRight) == CGPoint(x: 2504, y: 783))
    }

    @MainActor @Test func theClipboardIsConcealedAndCleared() async throws {
        let board = NSPasteboard.withUniqueName()
        defer { board.releaseGlobally() }
        let clipboard = CodeClipboard(board: board)
        clipboard.copy("482913", clearAfter: .milliseconds(50))
        #expect(board.string(forType: .string) == "482913")
        #expect(board.types?.contains(.init("org.nspasteboard.ConcealedType")) == true)
        try await Task.sleep(for: .milliseconds(400))
        #expect(board.string(forType: .string) == nil)
    }

    @MainActor @Test func theClipboardIsLeftAloneWhenItChanged() async throws {
        let board = NSPasteboard.withUniqueName()
        defer { board.releaseGlobally() }
        let clipboard = CodeClipboard(board: board)
        clipboard.copy("482913", clearAfter: .milliseconds(50))
        board.clearContents()
        board.setString("something else", forType: .string)
        try await Task.sleep(for: .milliseconds(400))
        clipboard.clearNow()
        #expect(board.string(forType: .string) == "something else")
        clipboard.copy("482913", clearAfter: nil)
        clipboard.clearNow()
        #expect(board.string(forType: .string) == "482913")
    }
}

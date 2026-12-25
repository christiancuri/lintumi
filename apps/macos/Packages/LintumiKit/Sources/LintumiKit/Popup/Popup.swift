import CoreGraphics
import Foundation

/// Where the pop-up sits on the screen.
public enum PopupPosition: String, Codable, CaseIterable, Sendable {
    case topCenter, topRight, bottomCenter, bottomRight
}

/// Pure, in AppKit coordinates (origin at the bottom left, y up).
public enum PopupPlacement {
    public static let edge: CGFloat = 40
    public static let side: CGFloat = 16

    /// The bottom left corner of a card of `size` inside `frame`, the screen without the menu bar and the Dock.
    public static func origin(in frame: CGRect, size: CGSize, position: PopupPosition) -> CGPoint {
        let x = switch position {
        case .topCenter, .bottomCenter: frame.midX - size.width / 2
        case .topRight, .bottomRight: frame.maxX - size.width - side
        }
        let y = switch position {
        case .bottomCenter, .bottomRight: frame.minY + edge
        case .topCenter: frame.maxY - size.height - edge
        case .topRight: frame.maxY - size.height - side
        }
        return CGPoint(x: x, y: y)
    }
}

/// How long the card stays. The pointer over it stops the clock.
public struct PopupClock: Equatable, Sendable {
    /// What the settings offer, in seconds.
    public static let choices = [5, 10, 20, 30, 60]
    public static let usual = 10

    /// The stored choice, when it is still one that the settings offer.
    public static func seconds(_ stored: Int?) -> Int { stored.flatMap { choices.contains($0) ? $0 : nil } ?? usual }

    private var left: TimeInterval
    private var runningSince: Date?

    public init(duration: TimeInterval = TimeInterval(usual), now: Date) {
        left = duration
        runningSince = now
    }

    public mutating func pause(now: Date) {
        left = remaining(now: now)
        runningSince = nil
    }

    /// Leaves time to read on after the pointer goes.
    public mutating func resume(now: Date, atLeast: TimeInterval = 2) {
        guard runningSince == nil else { return }
        left = max(left, atLeast)
        runningSince = now
    }

    public func remaining(now: Date) -> TimeInterval {
        max(0, left - (runningSince.map { now.timeIntervalSince($0) } ?? 0))
    }

    public var isPaused: Bool { runningSince == nil }
}

/// Which texts deserve the pop-up.
public enum PopupRule {
    public static let window: TimeInterval = 120

    /// `isHistory` is the first read of the account. `isKnown` is a text this Mac had already.
    public static func isFresh(_ message: Message, isKnown: Bool, isHistory: Bool, now: Date) -> Bool {
        guard message.direction == .incoming, !message.read, !isKnown, !isHistory else { return false }
        return abs(now.timeIntervalSince(Date(milliseconds: message.at))) <= window
    }
}

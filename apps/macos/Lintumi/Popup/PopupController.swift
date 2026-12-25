import AppKit
import LintumiKit
import SwiftUI

/// What is heard when a code arrives.
@MainActor
enum CodeSound {
    private static let sound = Bundle.main.url(forResource: "code", withExtension: "wav").flatMap { NSSound(contentsOf: $0, byReference: true) }

    static func play() {
        sound?.stop() // Two codes in a row are two sounds.
        sound?.play()
    }
}

/// Shows one card over every app and space, without ever taking the focus. A new card replaces the old one.
@MainActor
final class PopupController {
    private var panel: NSPanel?
    private var clock = PopupClock(now: .now)
    private var timer: Task<Void, Never>?

    func show(_ content: PopupCard.Content, _ preferences: Preferences, duration: TimeInterval? = nil, action: @escaping () -> Void = {}) {
        dismiss()
        let host = CardHost(rootView: PopupCard(content: content, action: action))
        host.onHover = { [weak self] in self?.hover($0) }
        host.setFrameSize(host.fittingSize)

        let panel = CardPanel(
            contentRect: NSRect(origin: .zero, size: host.frame.size), styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false
        )
        panel.isReleasedWhenClosed = false
        panel.contentView = host
        panel.backgroundColor = .clear
        panel.isOpaque = false
        panel.hasShadow = true
        panel.level = .statusBar
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        panel.hidesOnDeactivate = false
        panel.sharingType = preferences.hidesFromSharing ? .none : .readOnly
        if let screen = NSScreen.main {
            panel.setFrameOrigin(PopupPlacement.origin(in: screen.visibleFrame, size: panel.frame.size, position: preferences.position))
        }
        panel.orderFrontRegardless()
        self.panel = panel
        clock = PopupClock(duration: duration ?? TimeInterval(preferences.popupSeconds), now: .now)
        schedule()
    }

    func dismiss() {
        timer?.cancel()
        timer = nil
        panel?.orderOut(nil)
        panel = nil
    }

    private func hover(_ isOver: Bool) {
        if isOver {
            timer?.cancel()
            clock.pause(now: .now)
        } else {
            clock.resume(now: .now)
            schedule()
        }
    }

    private func schedule() {
        timer?.cancel()
        let left = clock.remaining(now: .now)
        timer = Task { [weak self] in
            try? await Task.sleep(for: .seconds(left))
            guard !Task.isCancelled else { return }
            self?.dismiss()
        }
    }
}

private final class CardPanel: NSPanel {
    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }
}

/// SwiftUI follows the pointer only in the active app, and this card lives over the others.
private final class CardHost: NSHostingView<PopupCard> {
    var onHover: (Bool) -> Void = { _ in }

    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        for area in trackingAreas where area.owner === self && area.userInfo?["card"] != nil { removeTrackingArea(area) }
        addTrackingArea(NSTrackingArea(rect: .zero, options: [.mouseEnteredAndExited, .activeAlways, .inVisibleRect], owner: self, userInfo: ["card": true]))
    }

    override func mouseEntered(with event: NSEvent) {
        super.mouseEntered(with: event)
        if event.trackingArea?.userInfo?["card"] != nil { onHover(true) }
    }

    override func mouseExited(with event: NSEvent) {
        super.mouseExited(with: event)
        if event.trackingArea?.userInfo?["card"] != nil { onHover(false) }
    }
}

import AppKit
import SwiftUI

/// The bird in the menu bar: the panel on a click, a menu on a right click.
@MainActor
final class StatusItem: NSObject {
    fileprivate let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
    private let popover = NSPopover()
    private let updater: Updater
    private let makeMenu: () -> NSMenu
    /// 380 by 560, and the 13 points on each side that the popover keeps for its arrow and shadow.
    private static let panelSize = NSSize(width: 406, height: 586)

    init(model: AppModel, updater: Updater, makeMenu: @escaping () -> NSMenu) {
        self.updater = updater
        self.makeMenu = makeMenu
        super.init()
        followUpdates()
        item.button?.target = self
        item.button?.action = #selector(clicked)
        item.button?.sendAction(on: [.leftMouseUp, .rightMouseDown])
        popover.behavior = .transient
        popover.hasFullSizeContent = true // The arrow takes the panel's color.
        let panel = MenuPanel(model: model, updater: updater, close: { [weak self] in self?.popover.performClose(nil) })
        // The size is set here and not by SwiftUI, which gives it too late: the popover would be placed while empty,
        // and then grow up from the menu bar, out of the screen.
        let host = NSHostingController(rootView: panel)
        host.sizingOptions = []
        host.view.frame.size = Self.panelSize
        host.preferredContentSize = Self.panelSize
        popover.contentViewController = host
        popover.contentSize = Self.panelSize
    }

    @objc private func clicked() {
        let event = NSApp.currentEvent
        if event?.type == .rightMouseDown || event?.modifierFlags.contains(.control) == true { showMenu() } else { toggle() }
    }

    /// The item has a menu only while it is open: with one, macOS would open it on every click.
    private func showMenu() {
        popover.performClose(nil)
        item.menu = makeMenu()
        item.button?.performClick(nil)
        item.menu = nil
    }

    private func toggle() {
        if popover.isShown { popover.performClose(nil) } else { show() }
    }

    /// An update waits in the panel until somebody opens it, so the bird says that there is one.
    private func followUpdates() {
        let update = withObservationTracking { updater.availableVersion } onChange: { [weak self] in
            Task { @MainActor in self?.followUpdates() }
        }
        item.button?.image = Bird.menuBarImage(update: update)
    }

    private func show() {
        guard let button = item.button else { return }
        // It would follow the menu bar, which follows the wallpaper and not the chosen theme.
        popover.appearance = NSApp.effectiveAppearance
        popover.show(relativeTo: button.bounds, of: button, preferredEdge: .minY)
        popover.contentViewController?.view.window?.makeKey()
    }
}

#if DEBUG
extension StatusItem {
    /// Clicks the bird with a real event, for the demo.
    func click(_ types: [NSEvent.EventType], _ modifiers: NSEvent.ModifierFlags = []) {
        guard let button = item.button, let window = button.window else { return }
        let center = button.convert(NSPoint(x: button.bounds.midX, y: button.bounds.midY), to: nil)
        for type in types {
            let event = NSEvent.mouseEvent(
                with: type, location: center, modifierFlags: modifiers, timestamp: ProcessInfo.processInfo.systemUptime,
                windowNumber: window.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1
            )
            if let event { NSApp.postEvent(event, atStart: false) }
        }
    }
}
#endif

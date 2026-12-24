import AppKit
import SwiftUI

/// The bird in the menu bar and the panel under it.
@MainActor
final class StatusItem: NSObject {
    private let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
    private let popover = NSPopover()

    init(model: AppModel, updater: Updater) {
        super.init()
        item.button?.image = Bird.menuBarImage()
        item.button?.target = self
        item.button?.action = #selector(toggle)
        popover.behavior = .transient
        popover.hasFullSizeContent = true // The arrow takes the panel's color.
        let panel = MenuPanel(model: model, updater: updater, close: { [weak self] in self?.popover.performClose(nil) })
        popover.contentViewController = NSHostingController(rootView: panel)
        popover.contentSize = NSSize(width: 380, height: 560)
    }

    @objc func toggle() {
        if popover.isShown { popover.performClose(nil) } else { show() }
    }

    func show() {
        guard let button = item.button else { return }
        // It would follow the menu bar, which follows the wallpaper and not the chosen theme.
        popover.appearance = NSApp.effectiveAppearance
        popover.show(relativeTo: button.bounds, of: button, preferredEdge: .minY)
        popover.contentViewController?.view.window?.makeKey()
    }
}

import AppKit
import SwiftUI

/// The main window and the settings. The app is in the Dock only while one of them is open.
@MainActor
final class Windows: NSObject, NSWindowDelegate {
    private let model: AppModel
    private let updater: Updater
    private(set) var main: NSWindow?
    private(set) var settings: NSWindow?

    init(model: AppModel, updater: Updater) {
        self.model = model
        self.updater = updater
    }

    func showMain() {
        if main == nil {
            main = make(RootView(model: model), size: NSSize(width: 1280, height: 800), minimum: NSSize(width: 960, height: 600), name: "main")
        }
        present(main)
        model.isMainOpen = true
        model.startLinking()
    }

    func showSettings(_ pane: SettingsPane? = nil) {
        if let pane { model.settingsPane = pane }
        if settings == nil {
            let size = NSSize(width: 932, height: 720)
            settings = make(SettingsView(model: model, updater: updater), size: size, minimum: size, name: "settings")
            settings?.styleMask.remove(.resizable)
        }
        present(settings)
    }

    func updateTitles() {
        main?.title = "lintumi"
        settings?.title = L("Settings")
    }

    private func make(_ view: some View, size: NSSize, minimum: NSSize, name: String) -> NSWindow {
        let window = NSWindow(
            contentRect: NSRect(origin: .zero, size: size),
            styleMask: [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView], backing: .buffered, defer: false
        )
        window.titlebarAppearsTransparent = true
        window.titleVisibility = .hidden
        window.isReleasedWhenClosed = false
        window.isMovableByWindowBackground = false
        window.delegate = self
        let host = NSHostingView(rootView: view.ignoresSafeArea())
        host.sizingOptions = []
        window.contentView = host
        window.contentMinSize = minimum
        window.setContentSize(size)
        window.center()
        #if DEBUG
        if Demo.isActive { return window }
        #endif
        window.setFrameAutosaveName(name)
        return window
    }

    private func present(_ window: NSWindow?) {
        updateTitles()
        NSApp.setActivationPolicy(.regular)
        NSApp.activate()
        window?.makeKeyAndOrderFront(nil)
    }

    // MARK: - NSWindowDelegate

    func windowDidBecomeKey(_ notification: Notification) {
        guard notification.object as? NSWindow == main else { return }
        model.isWindowKey = true
        model.markSelectionRead()
    }

    func windowDidResignKey(_ notification: Notification) {
        if notification.object as? NSWindow == main { model.isWindowKey = false }
    }

    func windowWillClose(_ notification: Notification) {
        let closing = notification.object as? NSWindow
        if closing == main {
            model.isMainOpen = false
            model.stopLinking()
        }
        if closing == settings {
            settings = nil
            model.settingsPane = .general
        }
        let others = [main, settings].compactMap(\.self).filter { $0 != closing && ($0.isVisible || $0.isMiniaturized) }
        if others.isEmpty { NSApp.setActivationPolicy(.accessory) }
    }
}

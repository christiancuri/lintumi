import AppKit

extension NSApplication {
    /// Puts the app in the Dock and in front, with a menu bar that works.
    ///
    /// When an app that is already active, as after a click on the bird, goes from the menu bar to the Dock, macOS draws
    /// its menus but ignores clicks on them until the app is activated again. So the Dock takes the focus for a moment.
    func showInDock() {
        let needsMenus = activationPolicy() != .regular
        setActivationPolicy(.regular)
        activate()
        guard needsMenus else { return }
        Task {
            // The change of policy activates the app once more by itself. Before that, giving the focus away does nothing.
            try? await Task.sleep(for: .milliseconds(150))
            guard isActive, let dock = NSRunningApplication.runningApplications(withBundleIdentifier: "com.apple.dock").first else { return }
            yieldActivation(to: dock)
            dock.activate(from: .current)
            for _ in 0 ..< 30 where isActive { try? await Task.sleep(for: .milliseconds(10)) }
            activate()
        }
    }
}

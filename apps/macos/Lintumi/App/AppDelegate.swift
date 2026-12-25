import AppKit
import LintumiKit

@MainActor
final class AppDelegate: NSObject, NSApplicationDelegate {
    private var model: AppModel?
    private var windows: Windows?
    private var statusItem: StatusItem?
    private var updater: Updater?
    private var lock: InstanceLock?

    func applicationDidFinishLaunching(_ notification: Notification) {
        #if DEBUG
        if let demo = Demo.launch() { return start(demo.model, updater: Updater(starts: false)) { demo.show($0, $1) } }
        #endif
        let bundleID = Bundle.main.bundleIdentifier ?? "com.lintumi.mac"
        let directory = URL.applicationSupportDirectory.appending(path: bundleID)
        lock = InstanceLock(url: directory.appending(path: "instance.lock"))
        guard lock != nil else {
            log.notice("another copy is running")
            let others = NSRunningApplication.runningApplications(withBundleIdentifier: bundleID).filter { $0 != .current }
            others.first?.activate()
            return NSApp.terminate(nil)
        }
        let model = AppModel(preferences: Preferences(), accounts: KeychainAccountStore(service: bundleID), directory: directory, notifier: SystemNotifier())
        model.start()
        start(model, updater: Updater()) { windows, _ in
            // Nothing works before linking, so that is the first thing to see.
            if model.phase == .unlinked { windows.showMain() }
        }
        NSWorkspace.shared.notificationCenter.addObserver(forName: NSWorkspace.didWakeNotification, object: nil, queue: .main) { _ in
            MainActor.assumeIsolated { model.wake() }
        }
    }

    private func start(_ model: AppModel, updater: Updater, then: (Windows, StatusItem) -> Void) {
        model.preferences.applyTheme()
        let windows = Windows(model: model, updater: updater)
        let statusItem = StatusItem(model: model, updater: updater) {
            MainMenu.bird(target: self, isLinked: model.phase == .linked, hasUpdates: updater.isAvailable)
        }
        self.model = model
        self.updater = updater
        self.windows = windows
        self.statusItem = statusItem
        model.showMain = { windows.showMain() }
        model.showSettings = { windows.showSettings($0) }
        MainMenu.install(target: self, hasUpdates: updater.isAvailable)
        followLanguage()
        then(windows, statusItem)
    }

    /// AppKit menus and titles do not follow the language by themselves.
    private func followLanguage() {
        withObservationTracking { _ = Localizer.shared.bundle } onChange: { [weak self] in
            Task { @MainActor in
                guard let self else { return }
                MainMenu.install(target: self, hasUpdates: self.updater?.isAvailable == true)
                self.windows?.updateTitles()
                self.model?.notifier.updateButtons()
                self.followLanguage()
            }
        }
    }

    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows: Bool) -> Bool {
        windows?.showMain()
        return false
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { false }

    func applicationWillTerminate(_ notification: Notification) { model?.clipboard.clearNow() }

    // MARK: - Menu

    @objc func openSettings() { windows?.showSettings() }
    @objc func checkForUpdates() { updater?.check() }
    @objc func openMain() { windows?.showMain() }
    @objc func newText() {
        if model?.phase == .linked { model?.writeNew() } else { windows?.showMain() }
    }
    @objc func search() {
        windows?.showMain()
        model?.searchFocus += 1
    }
}

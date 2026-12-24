import AppKit
import Observation
import Sparkle

/// Sparkle updates. The feed and the public key come from Info.plist (project.yml); without a key there are no
/// updates, and nothing about them is shown.
///
/// Scheduled checks are gentle: Sparkle shows its window only when it can be in focus, otherwise
/// ``availableVersion`` is set and the menu bar panel offers the update.
@MainActor
@Observable
final class Updater {
    @ObservationIgnored private let controller: SPUStandardUpdaterController?
    @ObservationIgnored private let driver = UserDriver()

    var checksAutomatically: Bool {
        didSet { controller?.updater.automaticallyChecksForUpdates = checksAutomatically }
    }

    /// Found by a scheduled check, and not looked at yet.
    fileprivate(set) var availableVersion: String?

    init(starts: Bool = true, bundle: Bundle = .main) {
        controller = starts && Self.isConfigured(bundle)
            ? SPUStandardUpdaterController(startingUpdater: true, updaterDelegate: nil, userDriverDelegate: driver) : nil
        checksAutomatically = controller?.updater.automaticallyChecksForUpdates ?? false
        driver.updater = self
    }

    var isAvailable: Bool {
        #if DEBUG
        // The demo shows what people see, and checks nothing.
        if Demo.isActive { return true }
        #endif
        return controller != nil
    }

    func check() { controller?.checkForUpdates(nil) }

    private static func isConfigured(_ bundle: Bundle) -> Bool {
        let feed = (bundle.object(forInfoDictionaryKey: "SUFeedURL") as? String).flatMap(URL.init(string:))
        let key = bundle.object(forInfoDictionaryKey: "SUPublicEDKey") as? String ?? ""
        return feed?.scheme == "https" && !key.isEmpty
    }
}

@MainActor
private final class UserDriver: NSObject, @preconcurrency SPUStandardUserDriverDelegate {
    weak var updater: Updater?

    var supportsGentleScheduledUpdateReminders: Bool { true }

    func standardUserDriverShouldHandleShowingScheduledUpdate(_ update: SUAppcastItem, andInImmediateFocus immediateFocus: Bool) -> Bool {
        immediateFocus
    }

    func standardUserDriverWillHandleShowingUpdate(_ handleShowingUpdate: Bool, forUpdate update: SUAppcastItem, state: SPUUserUpdateState) {
        if handleShowingUpdate {
            // From the menu bar alone, the window would open behind other apps.
            NSApp.setActivationPolicy(.regular)
            NSApp.activate()
        } else {
            updater?.availableVersion = update.displayVersionString
        }
    }

    func standardUserDriverDidReceiveUserAttention(forUpdate update: SUAppcastItem) { updater?.availableVersion = nil }
    func standardUserDriverWillFinishUpdateSession() { updater?.availableVersion = nil }
}

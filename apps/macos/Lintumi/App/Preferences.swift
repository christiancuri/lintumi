import AppKit
import LintumiKit
import Observation

enum AppTheme: String, CaseIterable { case system, light, dark }

/// What the user chose, kept in the app's defaults.
@MainActor
@Observable
final class Preferences {
    @ObservationIgnored private let defaults: UserDefaults

    var showsCodes: Bool { didSet { defaults.set(showsCodes, forKey: "showsCodes") } }
    var copiesCodes: Bool { didSet { defaults.set(copiesCodes, forKey: "copiesCodes") } }
    var clearsClipboard: Bool { didSet { defaults.set(clearsClipboard, forKey: "clearsClipboard") } }
    var marksRead: Bool { didSet { defaults.set(marksRead, forKey: "marksRead") } }
    var hidesFromSharing: Bool { didSet { defaults.set(hidesFromSharing, forKey: "hidesFromSharing") } }
    var playsSound: Bool { didSet { defaults.set(playsSound, forKey: "playsSound") } }
    var notifiesTexts: Bool { didSet { defaults.set(notifiesTexts, forKey: "notifiesTexts") } }
    var showsNotificationText: Bool { didSet { defaults.set(showsNotificationText, forKey: "showsNotificationText") } }
    var playsNotificationSound: Bool { didSet { defaults.set(playsNotificationSound, forKey: "playsNotificationSound") } }
    /// How long a card stays.
    var popupSeconds: Int { didSet { defaults.set(popupSeconds, forKey: "popupSeconds") } }
    var position: PopupPosition { didSet { defaults.set(position.rawValue, forKey: "position") } }
    var language: AppLanguage {
        didSet {
            defaults.set(language.rawValue, forKey: "language")
            Localizer.shared.use(language)
        }
    }
    var theme: AppTheme {
        didSet {
            defaults.set(theme.rawValue, forKey: "theme")
            applyTheme()
        }
    }
    /// Nil means the server this build was made for.
    var customServer: String? { didSet { defaults.set(customServer, forKey: "server") } }

    init(defaults: UserDefaults = .standard) {
        self.defaults = defaults
        func flag(_ key: String, _ initial: Bool) -> Bool { defaults.object(forKey: key) as? Bool ?? initial }
        showsCodes = flag("showsCodes", true)
        copiesCodes = flag("copiesCodes", false)
        clearsClipboard = flag("clearsClipboard", true)
        marksRead = flag("marksRead", true)
        hidesFromSharing = flag("hidesFromSharing", true)
        playsSound = flag("playsSound", true)
        notifiesTexts = flag("notifiesTexts", true)
        showsNotificationText = flag("showsNotificationText", true)
        playsNotificationSound = flag("playsNotificationSound", true)
        popupSeconds = PopupClock.seconds(defaults.object(forKey: "popupSeconds") as? Int)
        position = defaults.string(forKey: "position").flatMap(PopupPosition.init) ?? .bottomCenter
        language = defaults.string(forKey: "language").flatMap(AppLanguage.init) ?? .system
        theme = defaults.string(forKey: "theme").flatMap(AppTheme.init) ?? .system
        customServer = defaults.string(forKey: "server")
        Localizer.shared.use(language)
    }

    func applyTheme() {
        NSApp.appearance = switch theme {
        case .system: nil
        case .light: NSAppearance(named: .aqua)
        case .dark: NSAppearance(named: .darkAqua)
        }
    }

    static let defaultServer = Bundle.main.object(forInfoDictionaryKey: "LintumiServer") as? String ?? ""

    var server: URL { customServer.flatMap(Self.serverURL) ?? Self.serverURL(Self.defaultServer) ?? URL(filePath: "/") }

    /// Only https, except for a server on this very Mac.
    static func serverURL(_ text: String) -> URL? {
        guard let url = URL(string: text.trimmingCharacters(in: .whitespacesAndNewlines)), let host = url.host(), !host.isEmpty else { return nil }
        let isHere = ["localhost", "127.0.0.1"].contains(host)
        return url.scheme == "https" || (url.scheme == "http" && isHere) ? url : nil
    }
}

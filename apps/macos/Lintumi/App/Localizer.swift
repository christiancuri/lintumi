import Foundation
import Observation

enum AppLanguage: String, CaseIterable {
    case system, english = "en", portuguese = "pt-BR"
}

/// The strings of the chosen language, changed without a restart. Views that read one follow the choice.
@MainActor
@Observable
final class Localizer {
    static let shared = Localizer()

    private(set) var bundle = Bundle.main
    /// The user's own region and clock, in the language of the app.
    private(set) var locale = Locale.current

    func use(_ language: AppLanguage) {
        let code = language == .system ? Bundle.main.preferredLocalizations.first ?? "en" : language.rawValue
        bundle = Bundle.main.path(forResource: code, ofType: "lproj").flatMap(Bundle.init(path:)) ?? .main
        var components = Locale.Components(locale: .current)
        components.languageComponents = Locale.Language.Components(identifier: code)
        if components.languageComponents.region == nil { components.languageComponents.region = Locale.current.region }
        locale = Locale(components: components)
    }
}

/// A string of the catalog, in the language of the app.
@MainActor
func L(_ key: String.LocalizationValue) -> String {
    String(localized: key, bundle: Localizer.shared.bundle, locale: Localizer.shared.locale)
}

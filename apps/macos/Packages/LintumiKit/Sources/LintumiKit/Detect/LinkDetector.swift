import Foundation

/// Finds a sign-in link. Strict on purpose, since links in texts are also how people get fooled: it must be
/// https, look like a sign-in in its own address and come with words about signing in.
public enum LinkDetector {
    private static let words = CodeDetector.regex(
        #"\b(log ?in|sign ?in|log-in|sign-in|entrar|acessar|acesse|magic link|link de acesso|iniciar sess[aã]o)\b"#
    )
    private static let hints = ["login", "log-in", "signin", "sign-in", "sign_in", "magic", "auth", "entrar", "acesso"]
    private static let detector = try? NSDataDetector(types: NSTextCheckingResult.CheckingType.link.rawValue)

    public static func find(_ text: String) -> URL? {
        let range = NSRange(location: 0, length: (text as NSString).length)
        guard words.firstMatch(in: text.lowercased(), range: NSRange(location: 0, length: (text.lowercased() as NSString).length)) != nil
        else { return nil }
        let links = detector?.matches(in: text, range: range).compactMap(\.url) ?? []
        return links.first { url in
            guard url.scheme?.lowercased() == "https", url.host() != nil, url.user() == nil else { return false }
            let address = (url.path() + "?" + (url.query() ?? "")).lowercased()
            return hints.contains { address.contains($0) }
        }
    }
}

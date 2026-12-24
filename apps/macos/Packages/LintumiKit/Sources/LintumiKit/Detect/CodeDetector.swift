import Foundation

/// Finds a one-time code in a text. Pure: nothing leaves the Mac. The same rules as the phone's
/// `CodeDetector.kt`, checked with the same cases.
public enum CodeDetector {
    private static let keyword = regex(
        #"\b(otp|pin|token|2fa|mfa|senha|password|passcode|codigo|code|cod|verif\w*|autentic\w*|authent\w*|"#
            + #"confirmacao|confirmation|login|log in|sign in|one[- ]time|clave)\b"#
    )
    private static let candidate = regex(#"(?<![\p{L}\p{N}])(?:[A-Z]{1,3}-)?(\d{3}[ -]\d{3}|[A-Z0-9]{4,8})(?![\p{L}\p{N}])"#)
    private static let notBefore = regex(
        #"(r\$|us\$|\$|€|£|final|ending|cartao|card|pedido|order|protocolo|protocol|conta|account|cep|cpf|cnpj|"#
            + #"tel|telefone|phone|ligue|call|valor|cupom|coupon|promo|desconto|agencia|fatura|invoice)[\s:.#nº°*x-]*$"#
    )
    private static let notAfter = regex(
        #"^\s*(reais|brl|usd|eur|min\b|minutos|minutes|horas|hours|dias|days|pontos|points|mb|gb|km|%|h\b)"#
    )
    private static let near = 60

    public static func find(_ text: String) -> String? {
        let source = text as NSString
        let folded = fold(text) as NSString
        let keys = keyword.matches(in: folded as String, range: NSRange(location: 0, length: folded.length)).map(\.range)
        guard !keys.isEmpty else { return nil }
        var best: (distance: Int, code: String)?
        for match in candidate.matches(in: text, range: NSRange(location: 0, length: source.length)) {
            let start = match.range.location, end = NSMaxRange(match.range)
            let group = source.substring(with: match.range(at: 1))
            guard group.contains(where: \.isASCIIDigit), cleanEdges(source, start, end) else { continue }
            let from = max(0, start - 24)
            guard !found(notBefore, folded.substring(with: NSRange(location: from, length: start - from))),
                  !found(notAfter, folded.substring(from: end)) else { continue }
            let distance = keys.map { key in
                let last = NSMaxRange(key) - 1
                return last < start ? start - last : key.location >= end ? key.location - end + 15 : 0
            }.min() ?? .max
            guard distance <= near, distance < best?.distance ?? .max else { continue }
            best = (distance, group.filter { $0.isLetter || $0.isNumber })
        }
        return best?.code
    }

    /// `482 913` is easier to read than `482913`. Other lengths stay as they are.
    public static func display(_ code: String) -> String {
        guard code.count == 6, code.allSatisfy(\.isASCIIDigit) else { return code }
        return "\(code.prefix(3)) \(code.suffix(3))"
    }

    /// Dates, times, amounts, links and handles have these characters glued to the number.
    private static func cleanEdges(_ text: NSString, _ start: Int, _ end: Int) -> Bool {
        let before = character(text, start - 1), after = character(text, end)
        if let before, "$€£/\\_+@=&?*".contains(before) { return false }
        if let before, ":,.-".contains(before), isLetterOrDigit(character(text, start - 2)) { return false }
        if let after, "%/\\_@+=".contains(after) { return false }
        return !(after.map { ":,.-".contains($0) } == true && isLetterOrDigit(character(text, end + 1)))
    }

    private static func character(_ text: NSString, _ index: Int) -> Character? {
        guard index >= 0, index < text.length, let scalar = Unicode.Scalar(text.character(at: index)) else { return nil }
        return Character(scalar)
    }

    private static func isLetterOrDigit(_ character: Character?) -> Bool { character.map { $0.isLetter || $0.isNumber } ?? false }

    /// Lower case without accents, one unit for each unit, so that positions match the original.
    private static func fold(_ text: String) -> String {
        let units = text.utf16.map { unit -> UInt16 in
            guard let scalar = Unicode.Scalar(unit) else { return unit }
            let base = String(scalar).decomposedStringWithCanonicalMapping.unicodeScalars.first ?? scalar
            let lower = String(base).lowercased().utf16
            return lower.count == 1 ? lower.first ?? unit : unit
        }
        return NSString(characters: units, length: units.count) as String
    }

    private static func found(_ regex: NSRegularExpression, _ text: String) -> Bool {
        regex.firstMatch(in: text, range: NSRange(location: 0, length: (text as NSString).length)) != nil
    }

    static func regex(_ pattern: String) -> NSRegularExpression {
        guard let regex = try? NSRegularExpression(pattern: pattern) else { preconditionFailure("bad pattern") }
        return regex
    }
}

extension Character {
    var isASCIIDigit: Bool { isASCII && isNumber }
}

import Foundation

/// Phone numbers, short codes and senders with a name.
public enum Addresses {
    /// As on the phone: a sender with letters cannot get an answer.
    public static func canReply(_ address: String) -> Bool {
        !address.contains(where: \.isLetter) && address.contains(where: \.isNumber)
    }

    static func digits(_ address: String) -> String { address.filter(\.isASCIIDigit) }

    /// Long enough to be somebody's phone.
    public static func isPhone(_ address: String) -> Bool { canReply(address) && digits(address).count >= 7 }

    public static func isShortCode(_ address: String) -> Bool { canReply(address) && digits(address).count < 7 }

    /// Whether what was typed may be this known address: `5550-0118` and `+55 11 5550-0118`.
    static func mayBeSame(_ typed: String, _ known: String) -> Bool {
        if typed.lowercased() == known.lowercased() { return true }
        guard isPhone(typed), isPhone(known) else {
            return canReply(typed) && canReply(known) && digits(typed) == digits(known)
        }
        let a = digits(typed), b = digits(known)
        if typed.hasPrefix("+"), known.hasPrefix("+") { return a == b }
        let local = String(a.drop { $0 == "0" })
        return local.count >= 8 && b.hasSuffix(local)
    }

    /// Spaces out the numbers of Brazil and North America. Others stay as they are.
    public static func format(_ address: String) -> String {
        guard address.hasPrefix("+"), digits(address).count == address.count - 1 else { return address }
        let number = digits(address)
        if number.hasPrefix("55"), number.count == 12 || number.count == 13 {
            let local = number.dropFirst(4)
            return "+55 \(number.dropFirst(2).prefix(2)) \(local.dropLast(4))-\(local.suffix(4))"
        }
        if number.hasPrefix("1"), number.count == 11 {
            return "+1 \(number.dropFirst().prefix(3)) \(number.dropFirst(4).prefix(3))-\(number.suffix(4))"
        }
        return address
    }

    /// Two letters of a name, or nil when there is none.
    public static func initials(_ name: String) -> String? {
        let words = name.split(whereSeparator: \.isWhitespace).compactMap { $0.first { $0.isLetter } }
        guard let first = words.first else { return nil }
        if words.count > 1, let last = words.last { return "\(first)\(last)".uppercased() }
        return String(name.filter(\.isLetter).prefix(2)).uppercased()
    }
}

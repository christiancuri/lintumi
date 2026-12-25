import CryptoKit
import Foundation

/// Ids the phone makes. The Mac needs them only to check that it agrees with the contract.
public enum RecordID {
    public static func make(convKey: String, text: String) throws -> String {
        let mac = try HMAC<SHA256>.authenticationCode(for: Data(text.utf8), using: SymmetricKey(data: Base64URL.decode(convKey)))
        return Base64URL.encode(Data(mac).prefix(16))
    }

    /// Sorted by UTF-8 bytes, which is not how Swift compares strings.
    public static func conversationText(_ addresses: [String]) -> String {
        "conv|" + addresses.sorted { $0.utf8.lexicographicallyPrecedes($1.utf8) }.joined(separator: ",")
    }

    public static func messageText(installID: String, provider: String, rowID: String) -> String {
        "msg|\(installID)|\(provider)|\(rowID)"
    }

    public static func contactText(_ address: String) -> String { "contact|\(address)" }

    /// `subscriptionID` is Android's number for the line.
    public static func simText(installID: String, subscriptionID: String) -> String { "sim|\(installID)|\(subscriptionID)" }
}

/// What the QR code says.
public struct PairingLink: Equatable, Sendable {
    public let pairingID: String
    public let publicKey: String
    public let secret: Data

    public init(pairingID: String, publicKey: String, secret: Data) {
        self.pairingID = pairingID
        self.publicKey = publicKey
        self.secret = secret
    }

    public var text: String { "lintumi://link?id=\(pairingID)&k=\(publicKey)&s=\(Base64URL.encode(secret))" }
}

import CryptoKit
import Foundation

/// Links this Mac to a phone: makes the QR code, then waits for the phone to scan it.
public struct Linker: Sendable {
    public struct Offer: Sendable {
        public let link: PairingLink
        public let expiresAt: Date
        let pollToken: String
        let key: P256.KeyAgreement.PrivateKey
    }

    /// The code was used or expired. After a lost answer to a claim, too: the server gives the session only once.
    public struct CodeSpent: Error {}

    private let api: APIClient
    private let store: any AccountStore

    public init(server: URL, transport: any Transport, store: any AccountStore) {
        api = APIClient(server: server, transport: transport, store: store, account: nil)
        self.store = store
    }

    public func offer(deviceName: String) async throws -> Offer {
        let key = P256.KeyAgreement.PrivateKey()
        let publicKey = Base64URL.encode(key.publicKey.x963Representation)
        let trimmed = deviceName.trimmingCharacters(in: .whitespacesAndNewlines)
        let pairing: CreatedPairing = try await api.call(
            "POST", "pairings",
            body: ["publicKey": publicKey, "kind": "macos", "name": trimmed.isEmpty ? "Mac" : String(trimmed.prefix(80))], auth: false
        )
        let secret = SymmetricKey(size: .bits256).withUnsafeBytes { Data($0) }
        return Offer(
            link: PairingLink(pairingID: pairing.id, publicKey: publicKey, secret: secret),
            expiresAt: Date(milliseconds: pairing.expiresAt), pollToken: pairing.pollToken, key: key
        )
    }

    /// Asks once. Nil while the phone has not approved it.
    public func claim(_ offer: Offer) async throws -> Account? {
        let data: Data, response: HTTPURLResponse
        do {
            (data, response) = try await api.raw(
                "POST", "pairings/\(offer.link.pairingID)/claim", body: ["pollToken": offer.pollToken], auth: false
            )
        } catch APIError.server(404, _), APIError.server(409, _), APIError.server(410, _) {
            throw CodeSpent()
        }
        guard response.statusCode == 200 else { return nil }
        let claimed = try JSONDecoder().decode(ClaimedPairing.self, from: data)
        let bundle = try Wrap.open(
            WrappedBundle(publicKey: claimed.publicKey, wrapped: claimed.wrapped), device: offer.key,
            context: .pair(id: offer.link.pairingID, secret: offer.link.secret)
        )
        let account = Account(
            userID: claimed.session.user.id, email: claimed.session.user.email, deviceID: claimed.session.device.id,
            accessToken: claimed.session.accessToken, refreshToken: claimed.session.refreshToken,
            bundle: bundle, deviceKey: Base64URL.encode(offer.key.rawRepresentation)
        )
        try store.save(account)
        return account
    }
}

extension Date {
    public init(milliseconds: Int64) { self.init(timeIntervalSince1970: Double(milliseconds) / 1000) }
    public var milliseconds: Int64 { Int64((timeIntervalSince1970 * 1000).rounded()) }
}

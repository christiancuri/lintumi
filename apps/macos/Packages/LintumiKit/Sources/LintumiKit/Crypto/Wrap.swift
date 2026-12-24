import CryptoKit
import Foundation

/// The account bundle, sealed by the phone for one device.
public struct WrappedBundle: Codable, Equatable, Sendable {
    /// The phone's one-time public key.
    public var publicKey: String
    public var wrapped: String

    public init(publicKey: String, wrapped: String) {
        self.publicKey = publicKey
        self.wrapped = wrapped
    }
}

/// What ties a wrap to its purpose.
public struct WrapContext: Equatable, Sendable {
    /// The QR code's secret, or empty for a rotation.
    public let secret: Data
    public let info: String

    public static func pair(id: String, secret: Data) -> WrapContext {
        WrapContext(secret: secret, info: "lintumi/v1/pair|\(id)")
    }

    public static func rotate(deviceID: String, epoch: Int) -> WrapContext {
        WrapContext(secret: Data(), info: "lintumi/v1/rotate|\(deviceID)|\(epoch)")
    }
}

public enum Wrap {
    /// The phone's side. The Mac never wraps: this is here for the vectors and the tests.
    static func seal(
        _ json: Data, for devicePublicKey: String, context: WrapContext,
        ephemeral: P256.KeyAgreement.PrivateKey = .init(), nonce: AES.GCM.Nonce = .init()
    ) throws -> WrappedBundle {
        let device = try Base64URL.decode(devicePublicKey)
        let phone = ephemeral.publicKey.x963Representation
        let key = try wrapKey(ephemeral, other: device, salt: device + phone, context: context)
        let box = try AES.GCM.seal(json, using: key, nonce: nonce, authenticating: Data(context.info.utf8))
        return WrappedBundle(
            publicKey: Base64URL.encode(phone),
            wrapped: "\(Base64URL.encode(Data(nonce))).\(Base64URL.encode(box.ciphertext + box.tag))"
        )
    }

    public static func open(_ value: WrappedBundle, device: P256.KeyAgreement.PrivateKey, context: WrapContext) throws -> AccountBundle {
        let parts = value.wrapped.split(separator: ".", omittingEmptySubsequences: false).map(String.init)
        guard parts.count == 2 else { throw CryptoError.malformed }
        let phone = try Base64URL.decode(value.publicKey)
        let key = try wrapKey(device, other: phone, salt: device.publicKey.x963Representation + phone, context: context)
        let json = try openGCM(key: key, nonce: Base64URL.decode(parts[0]), sealed: Base64URL.decode(parts[1]), aad: context.info)
        return try AccountBundle.parse(json)
    }

    /// The salt is over the new device's key first, then the phone's: the same on both sides.
    private static func wrapKey(
        _ own: P256.KeyAgreement.PrivateKey, other: Data, salt: Data, context: WrapContext
    ) throws -> SymmetricKey {
        guard let point = try? P256.KeyAgreement.PublicKey(x963Representation: other) else { throw CryptoError.cannotOpen }
        let shared = try own.sharedSecretFromKeyAgreement(with: point).withUnsafeBytes { Data($0) }
        return KeyRing.hkdf(shared + context.secret, salt: Data(SHA256.hash(data: salt)), info: context.info)
    }
}

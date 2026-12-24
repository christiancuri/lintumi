import CryptoKit
import Foundation

/// The account's secrets. Made by the phone, known to linked devices only.
public struct AccountBundle: Codable, Equatable, Sendable {
    public var v: Int
    public var epoch: Int
    /// The key of every epoch, so old records stay readable.
    public var keys: [String: String]
    /// Never rotates: record ids stay stable.
    public var convKey: String

    public init(v: Int = 1, epoch: Int, keys: [String: String], convKey: String) {
        self.v = v
        self.epoch = epoch
        self.keys = keys
        self.convKey = convKey
    }

    static func parse(_ json: Data) throws -> AccountBundle {
        let bundle = try JSONDecoder().decode(AccountBundle.self, from: json)
        guard bundle.v == 1, bundle.keys[String(bundle.epoch)] != nil,
              try Base64URL.decode(bundle.convKey).count == 32,
              try bundle.keys.values.allSatisfy({ try Base64URL.decode($0).count == 32 })
        else { throw CryptoError.malformed }
        return bundle
    }

    /// A rotation is wrapped without a shared secret, so anyone could make one. Only a device of the
    /// account knows the old keys: a bundle without them is a forgery, by the server for example.
    public func continues(_ old: AccountBundle) -> Bool {
        epoch > old.epoch && convKey == old.convKey && old.keys.allSatisfy { keys[$0.key] == $0.value }
    }
}

/// The derived AES keys of a bundle, ready to seal and open.
public struct KeyRing: Sendable {
    public let bundle: AccountBundle
    private let keys: [Int: SymmetricKey]

    public init(_ bundle: AccountBundle) throws {
        self.bundle = bundle
        var keys: [Int: SymmetricKey] = [:]
        for (epoch, value) in bundle.keys {
            guard let number = Int(epoch) else { throw CryptoError.malformed }
            keys[number] = try Self.encryptionKey(Base64URL.decode(value))
        }
        self.keys = keys
    }

    static func encryptionKey(_ key: Data) -> SymmetricKey {
        hkdf(key, salt: Data(count: 32), info: "lintumi/v1/enc")
    }

    static func hkdf(_ ikm: Data, salt: Data, info: String) -> SymmetricKey {
        HKDF<SHA256>.deriveKey(inputKeyMaterial: SymmetricKey(data: ikm), salt: salt, info: Data(info.utf8), outputByteCount: 32)
    }

    func key(_ epoch: Int) throws -> SymmetricKey {
        guard let key = keys[epoch] else { throw CryptoError.missingEpoch(epoch) }
        return key
    }
}

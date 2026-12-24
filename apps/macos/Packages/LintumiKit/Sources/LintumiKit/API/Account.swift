import CryptoKit
import Foundation
import Security

/// Everything secret this Mac keeps about the account. It lives in the Keychain, as one item.
public struct Account: Codable, Sendable {
    public var userID: String
    public var email: String
    public var deviceID: String
    var accessToken: String
    var refreshToken: String
    var bundle: AccountBundle
    /// The private half of the device key, base64url: rotated bundles are wrapped for it.
    var deviceKey: String

    func privateKey() throws -> P256.KeyAgreement.PrivateKey {
        try .init(rawRepresentation: Base64URL.decode(deviceKey))
    }
}

public protocol AccountStore: Sendable {
    func load() throws -> Account?
    func save(_ account: Account) throws
    func delete() throws
}

public struct KeychainError: Error { public let status: OSStatus }

/// One generic password, for this Mac only: it is not synced to iCloud.
public struct KeychainAccountStore: AccountStore {
    private let service: String

    public init(service: String) { self.service = service }

    private var query: [String: Any] {
        [kSecClass as String: kSecClassGenericPassword, kSecAttrService as String: service, kSecAttrAccount as String: "account"]
    }

    public func load() throws -> Account? {
        var query = query
        query[kSecReturnData as String] = true
        var result: CFTypeRef?
        let status = SecItemCopyMatching(query as CFDictionary, &result)
        if status == errSecItemNotFound { return nil }
        guard status == errSecSuccess, let data = result as? Data else { throw KeychainError(status: status) }
        return try JSONDecoder().decode(Account.self, from: data)
    }

    public func save(_ account: Account) throws {
        let data = try JSONEncoder().encode(account)
        var status = SecItemUpdate(query as CFDictionary, [kSecValueData as String: data] as CFDictionary)
        if status == errSecItemNotFound {
            var item = query
            item[kSecValueData as String] = data
            item[kSecAttrLabel as String] = "lintumi"
            status = SecItemAdd(item as CFDictionary, nil)
        }
        guard status == errSecSuccess else { throw KeychainError(status: status) }
    }

    public func delete() throws {
        let status = SecItemDelete(query as CFDictionary)
        guard status == errSecSuccess || status == errSecItemNotFound else { throw KeychainError(status: status) }
    }
}

import Foundation

/// Base64url without padding, as every binary value of the contract.
public enum Base64URL {
    public static func encode(_ data: some DataProtocol) -> String {
        Data(data).base64EncodedString()
            .replacingOccurrences(of: "+", with: "-")
            .replacingOccurrences(of: "/", with: "_")
            .replacingOccurrences(of: "=", with: "")
    }

    public static func decode(_ text: String) throws -> Data {
        guard text.utf8.allSatisfy(isAllowed) else { throw CryptoError.malformed }
        var base64 = text.replacingOccurrences(of: "-", with: "+").replacingOccurrences(of: "_", with: "/")
        base64 += String(repeating: "=", count: (4 - base64.count % 4) % 4)
        guard let data = Data(base64Encoded: base64) else { throw CryptoError.malformed }
        return data
    }

    private static func isAllowed(_ byte: UInt8) -> Bool {
        switch byte {
        case UInt8(ascii: "A")...UInt8(ascii: "Z"), UInt8(ascii: "a")...UInt8(ascii: "z"),
             UInt8(ascii: "0")...UInt8(ascii: "9"), UInt8(ascii: "-"), UInt8(ascii: "_"): true
        default: false
        }
    }
}

public enum CryptoError: Error, Equatable {
    case malformed
    /// Wrong key, wrong context or changed data.
    case cannotOpen
    /// The bundle has no key for this epoch: ask `GET /keys/me`.
    case missingEpoch(Int)
    /// A rotated bundle that does not continue the one this Mac has.
    case untrustedBundle
}

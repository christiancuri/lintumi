import CryptoKit
import Foundation

/// What a ciphertext is, bound to it so the server cannot move it around.
public enum EnvelopeKind: Sendable {
    case message, contact, sim, attachment
    case command(CommandType, expiresAt: Int64)

    var text: String {
        switch self {
        case .message: "message"
        case .contact: "contact"
        case .sim: "sim"
        case .attachment: "attachment"
        case let .command(type, expiresAt): "command:\(type.rawValue):\(expiresAt)"
        }
    }

    func aad(_ id: String) -> String { "lintumi/v1|\(text)|\(id)" }
}

extension KeyRing {
    /// `nonce` is for test vectors only: it must never repeat under one key.
    public func seal(_ plaintext: Data, kind: EnvelopeKind, id: String, nonce: AES.GCM.Nonce = .init()) throws -> String {
        let box = try AES.GCM.seal(plaintext, using: key(bundle.epoch), nonce: nonce, authenticating: Data(kind.aad(id).utf8))
        return "v1.\(bundle.epoch).\(Base64URL.encode(Data(nonce))).\(Base64URL.encode(box.ciphertext + box.tag))"
    }

    public func open(_ envelope: String, kind: EnvelopeKind, id: String) throws -> Data {
        let parts = envelope.split(separator: ".", omittingEmptySubsequences: false).map(String.init)
        guard parts.count == 4, parts[0] == "v1", let epoch = Int(parts[1]), epoch > 0 else { throw CryptoError.malformed }
        return try open(nonce: Base64URL.decode(parts[2]), sealed: Base64URL.decode(parts[3]), epoch: epoch, aad: kind.aad(id))
    }

    /// An attachment is raw bytes: `nonce || ciphertext || tag`.
    public func sealAttachment(_ plaintext: Data, id: String, nonce: AES.GCM.Nonce = .init()) throws -> Data {
        let box = try AES.GCM.seal(plaintext, using: key(bundle.epoch), nonce: nonce, authenticating: Data(EnvelopeKind.attachment.aad(id).utf8))
        return Data(nonce) + box.ciphertext + box.tag
    }

    public func openAttachment(_ body: Data, id: String, epoch: Int) throws -> Data {
        guard body.count >= 28 else { throw CryptoError.malformed }
        return try open(nonce: body.prefix(12), sealed: body.dropFirst(12), epoch: epoch, aad: EnvelopeKind.attachment.aad(id))
    }

    private func open(nonce: Data, sealed: Data, epoch: Int, aad: String) throws -> Data {
        try openGCM(key: key(epoch), nonce: nonce, sealed: sealed, aad: aad)
    }
}

func openGCM(key: SymmetricKey, nonce: Data, sealed: Data, aad: String) throws -> Data {
    guard nonce.count == 12, sealed.count >= 16 else { throw CryptoError.malformed }
    do {
        let box = try AES.GCM.SealedBox(nonce: .init(data: nonce), ciphertext: sealed.dropLast(16), tag: sealed.suffix(16))
        return try AES.GCM.open(box, using: key, authenticating: Data(aad.utf8))
    } catch {
        throw CryptoError.cannotOpen
    }
}

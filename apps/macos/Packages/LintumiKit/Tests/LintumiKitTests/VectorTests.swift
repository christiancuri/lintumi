import CryptoKit
import Foundation
@testable import LintumiKit
import Testing

/// The file every client must pass, read from the repository on purpose.
struct Vectors: Decodable {
    struct HKDFCase: Decodable { let name, ikm, salt, info, okm: String }
    struct EnvelopeCase: Decodable { let name: String; let epoch: Int; let kind, id, aad, nonce, plaintext, envelope: String }
    struct AttachmentCase: Decodable { let epoch: Int; let id, aad, nonce, plaintext, body: String }
    struct IDCase: Decodable { let kind, text, id: String; let addresses: [String]?; let installId, provider, rowId, address, subscriptionId: String? }
    struct IDs: Decodable { let convKey: String; let cases: [IDCase] }
    struct Pairing: Decodable {
        let pairingId, link, devicePrivateKey, devicePublicKey, phonePrivateKey, phonePublicKey, secret, info, nonce, bundleJson, wrapped: String
    }
    struct Rotation: Decodable {
        let deviceId: String; let epoch: Int
        let devicePrivateKey, devicePublicKey, phonePrivateKey, phonePublicKey, info, nonce, bundleJson, wrapped: String
    }
    let bundle: AccountBundle
    let hkdf: [HKDFCase]
    let envelopes: [EnvelopeCase]
    let attachments: [AttachmentCase]
    let ids: IDs
    let pairing: Pairing
    let rotation: Rotation

    static func load() throws -> Vectors {
        var root = URL(filePath: #filePath)
        for _ in 0..<7 { root.deleteLastPathComponent() }
        return try JSONDecoder().decode(Vectors.self, from: Data(contentsOf: root.appending(path: "packages/common/vectors/crypto.json")))
    }
}

func nonce(_ text: String) throws -> AES.GCM.Nonce { try .init(data: Base64URL.decode(text)) }
func privateKey(_ text: String) throws -> P256.KeyAgreement.PrivateKey { try .init(rawRepresentation: Base64URL.decode(text)) }

private func kind(_ text: String) throws -> EnvelopeKind {
    switch text {
    case "message": return .message
    case "contact": return .contact
    case "sim": return .sim
    default:
        let parts = text.split(separator: ":").map(String.init)
        return try .command(#require(CommandType(rawValue: parts[1])), expiresAt: #require(Int64(parts[2])))
    }
}

@Suite struct VectorTests {
    let vectors: Vectors
    init() throws { vectors = try Vectors.load() }

    private func ring(_ epoch: Int) throws -> KeyRing {
        var bundle = vectors.bundle
        bundle.epoch = epoch
        return try KeyRing(bundle)
    }

    @Test func hkdf() throws {
        #expect(!vectors.hkdf.isEmpty)
        for v in vectors.hkdf {
            let key = try KeyRing.hkdf(Base64URL.decode(v.ikm), salt: Base64URL.decode(v.salt), info: v.info)
            #expect(key.withUnsafeBytes { Base64URL.encode(Data($0)) } == v.okm, "\(v.name)")
        }
    }

    @Test func envelopes() throws {
        #expect(!vectors.envelopes.isEmpty)
        for v in vectors.envelopes {
            let kind = try kind(v.kind)
            #expect(kind.aad(v.id) == v.aad)
            #expect(try ring(v.epoch).seal(Data(v.plaintext.utf8), kind: kind, id: v.id, nonce: nonce(v.nonce)) == v.envelope, "\(v.name)")
            #expect(try ring(2).open(v.envelope, kind: kind, id: v.id) == Data(v.plaintext.utf8))
            #expect(throws: CryptoError.cannotOpen) { try ring(2).open(v.envelope, kind: kind, id: v.id + "x") }
        }
    }

    @Test func attachments() throws {
        #expect(!vectors.attachments.isEmpty)
        for v in vectors.attachments {
            let plain = try Base64URL.decode(v.plaintext)
            let body = try ring(v.epoch).sealAttachment(plain, id: v.id, nonce: nonce(v.nonce))
            #expect(Base64URL.encode(body) == v.body)
            #expect(try ring(2).openAttachment(body, id: v.id, epoch: v.epoch) == plain)
        }
    }

    @Test func ids() throws {
        #expect(!vectors.ids.cases.isEmpty)
        for v in vectors.ids.cases {
            let text = switch v.kind {
            case "conversation": RecordID.conversationText(v.addresses ?? [])
            case "message": RecordID.messageText(installID: v.installId ?? "", provider: v.provider ?? "", rowID: v.rowId ?? "")
            case "sim": RecordID.simText(installID: v.installId ?? "", subscriptionID: v.subscriptionId ?? "")
            default: RecordID.contactText(v.address ?? "")
            }
            #expect(text == v.text)
            #expect(try RecordID.make(convKey: vectors.ids.convKey, text: text) == v.id)
        }
    }

    @Test func pairing() throws {
        let v = vectors.pairing
        let secret = try Base64URL.decode(v.secret)
        #expect(PairingLink(pairingID: v.pairingId, publicKey: v.devicePublicKey, secret: secret).text == v.link)
        let context = WrapContext.pair(id: v.pairingId, secret: secret)
        #expect(context.info == v.info)
        let wrapped = try Wrap.seal(
            Data(v.bundleJson.utf8), for: v.devicePublicKey, context: context, ephemeral: privateKey(v.phonePrivateKey), nonce: nonce(v.nonce)
        )
        #expect(wrapped == WrappedBundle(publicKey: v.phonePublicKey, wrapped: v.wrapped))
        let device = try privateKey(v.devicePrivateKey)
        #expect(Base64URL.encode(device.publicKey.x963Representation) == v.devicePublicKey)
        #expect(try Wrap.open(wrapped, device: device, context: context) == AccountBundle.parse(Data(v.bundleJson.utf8)))
        // A server that does not know the QR code's secret cannot stand in the middle.
        #expect(throws: CryptoError.cannotOpen) {
            try Wrap.open(wrapped, device: device, context: .pair(id: v.pairingId, secret: Data(count: 32)))
        }
    }

    @Test func rotation() throws {
        let v = vectors.rotation
        let context = WrapContext.rotate(deviceID: v.deviceId, epoch: v.epoch)
        #expect(context.info == v.info)
        let wrapped = try Wrap.seal(
            Data(v.bundleJson.utf8), for: v.devicePublicKey, context: context, ephemeral: privateKey(v.phonePrivateKey), nonce: nonce(v.nonce)
        )
        #expect(wrapped == WrappedBundle(publicKey: v.phonePublicKey, wrapped: v.wrapped))
        #expect(try Wrap.open(wrapped, device: privateKey(v.devicePrivateKey), context: context) == vectors.bundle)
    }

    @Test func aRotatedBundleMustContinueTheOldOne() throws {
        let old = AccountBundle(epoch: 1, keys: ["1": try #require(vectors.bundle.keys["1"])], convKey: vectors.bundle.convKey)
        #expect(vectors.bundle.continues(old))
        #expect(!old.continues(vectors.bundle) && !old.continues(old))
        var forged = vectors.bundle
        forged.keys["1"] = forged.keys["2"]
        #expect(!forged.continues(old))
        forged = vectors.bundle
        forged.convKey = Base64URL.encode(Data(count: 32))
        #expect(!forged.continues(old))
    }

    @Test func aMissingEpochSaysSo() throws {
        let old = AccountBundle(epoch: 1, keys: ["1": try #require(vectors.bundle.keys["1"])], convKey: vectors.bundle.convKey)
        let envelope = try #require(vectors.envelopes.first { $0.epoch == 2 })
        #expect(throws: CryptoError.missingEpoch(2)) { try KeyRing(old).open(envelope.envelope, kind: .contact, id: envelope.id) }
    }
}

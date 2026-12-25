package com.lintumi.app.crypto

import java.math.BigInteger
import java.security.AlgorithmParameters
import java.security.GeneralSecurityException
import java.security.KeyFactory
import java.security.KeyPair
import java.security.KeyPairGenerator
import java.security.MessageDigest
import java.security.PrivateKey
import java.security.SecureRandom
import java.security.interfaces.ECPublicKey
import java.security.spec.ECGenParameterSpec
import java.security.spec.ECParameterSpec
import java.security.spec.ECPoint
import java.security.spec.ECPublicKeySpec
import java.util.Base64
import javax.crypto.Cipher
import javax.crypto.KeyAgreement
import javax.crypto.Mac
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.SecretKeySpec
import kotlinx.serialization.EncodeDefault
import kotlinx.serialization.ExperimentalSerializationApi
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json

/** The account's keys. Format and rules: docs/api.md, section 1. */
@OptIn(ExperimentalSerializationApi::class)
@Serializable
data class KeyBundle(@EncodeDefault val v: Int = 1, val epoch: Int, val keys: Map<String, String>, val convKey: String) {
    fun rotated() = copy(epoch = epoch + 1, keys = keys + ("${epoch + 1}" to Crypto.random(32).b64u()))

    companion object {
        fun create() = KeyBundle(epoch = 1, keys = mapOf("1" to Crypto.random(32).b64u()), convKey = Crypto.random(32).b64u())
    }
}

fun ByteArray.b64u(): String = Base64.getUrlEncoder().withoutPadding().encodeToString(this)
fun String.unb64u(): ByteArray = Base64.getUrlDecoder().decode(this)

object Crypto {
    private val secureRandom = SecureRandom()
    private const val NONCE = 12

    fun random(size: Int) = ByteArray(size).also(secureRandom::nextBytes)

    fun hmac(key: ByteArray, data: ByteArray): ByteArray =
        Mac.getInstance("HmacSHA256").apply { init(SecretKeySpec(key, "HmacSHA256")) }.doFinal(data)

    /** RFC 5869, for outputs of up to 32 bytes. */
    fun hkdf(ikm: ByteArray, salt: ByteArray, info: ByteArray): ByteArray = hmac(hmac(salt, ikm), info + 1.toByte())

    fun encryptionKey(bundle: KeyBundle, epoch: Int): ByteArray {
        val key = bundle.keys["$epoch"] ?: throw GeneralSecurityException("Unknown epoch")
        return hkdf(key.unb64u(), ByteArray(32), "lintumi/v1/enc".toByteArray())
    }

    fun gcmSeal(key: ByteArray, nonce: ByteArray, aad: ByteArray, plain: ByteArray): ByteArray = gcm(Cipher.ENCRYPT_MODE, key, nonce, aad, plain)
    fun gcmOpen(key: ByteArray, nonce: ByteArray, aad: ByteArray, sealed: ByteArray): ByteArray = gcm(Cipher.DECRYPT_MODE, key, nonce, aad, sealed)

    private fun gcm(mode: Int, key: ByteArray, nonce: ByteArray, aad: ByteArray, input: ByteArray): ByteArray =
        Cipher.getInstance("AES/GCM/NoPadding").run {
            init(mode, SecretKeySpec(key, "AES"), GCMParameterSpec(128, nonce))
            updateAAD(aad)
            doFinal(input)
        }

    private fun aad(kind: String, id: String) = "lintumi/v1|$kind|$id".toByteArray()

    fun seal(bundle: KeyBundle, kind: String, id: String, plain: ByteArray, nonce: ByteArray = random(NONCE)): String =
        "v1.${bundle.epoch}.${nonce.b64u()}.${gcmSeal(encryptionKey(bundle, bundle.epoch), nonce, aad(kind, id), plain).b64u()}"

    fun open(bundle: KeyBundle, kind: String, id: String, envelope: String): ByteArray {
        val parts = envelope.split('.')
        if (parts.size != 4 || parts[0] != "v1") throw GeneralSecurityException("Bad envelope")
        val epoch = parts[1].toIntOrNull() ?: throw GeneralSecurityException("Bad envelope")
        return gcmOpen(encryptionKey(bundle, epoch), parts[2].unb64u(), aad(kind, id), parts[3].unb64u())
    }

    /** Attachment bodies are raw bytes: nonce, ciphertext and tag. */
    fun sealFile(bundle: KeyBundle, id: String, plain: ByteArray): ByteArray {
        val nonce = random(NONCE)
        return nonce + gcmSeal(encryptionKey(bundle, bundle.epoch), nonce, aad("attachment", id), plain)
    }

    fun openFile(bundle: KeyBundle, epoch: Int, id: String, sealed: ByteArray): ByteArray {
        if (sealed.size < NONCE + 16) throw GeneralSecurityException("Bad attachment")
        return gcmOpen(encryptionKey(bundle, epoch), sealed.copyOf(NONCE), aad("attachment", id), sealed.copyOfRange(NONCE, sealed.size))
    }

    fun id(bundle: KeyBundle, text: String): String = hmac(bundle.convKey.unb64u(), text.toByteArray()).copyOf(16).b64u()

    /** Sorted by code point, as every other client does; Kotlin's own order differs outside the basic plane. */
    fun simText(installId: String, subscriptionId: Int): String = "sim|$installId|$subscriptionId"

    fun conversationText(normalized: List<String>): String = "conv|" + normalized.sortedWith(byCodePoint).joinToString(",")

    private val byCodePoint = Comparator<String> { a, b ->
        val left = a.codePoints().toArray()
        val right = b.codePoints().toArray()
        val at = left.indices.firstOrNull { it >= right.size || left[it] != right[it] }
        if (at == null) left.size - right.size else if (at >= right.size) 1 else left[at].compareTo(right[at])
    }

    // --- Linking ---

    fun newKeyPair(): KeyPair = KeyPairGenerator.getInstance("EC").apply { initialize(ECGenParameterSpec("secp256r1")) }.generateKeyPair()

    fun encodePublic(key: ECPublicKey): ByteArray = byteArrayOf(4) + key.w.affineX.fixed() + key.w.affineY.fixed()

    fun decodePublic(bytes: ByteArray): ECPublicKey {
        if (bytes.size != 65 || bytes[0] != 4.toByte()) throw GeneralSecurityException("Bad public key")
        val spec = AlgorithmParameters.getInstance("EC").apply { init(ECGenParameterSpec("secp256r1")) }.getParameterSpec(ECParameterSpec::class.java)
        val x = BigInteger(1, bytes.copyOfRange(1, 33))
        val y = BigInteger(1, bytes.copyOfRange(33, 65))
        // A point off the curve would leak the private key, and not every provider checks it.
        val p = (spec.curve.field as java.security.spec.ECFieldFp).p
        val onCurve = x < p && y < p && (y * y).mod(p) == (x.pow(3) + spec.curve.a * x + spec.curve.b).mod(p)
        if (!onCurve) throw GeneralSecurityException("Bad public key")
        return KeyFactory.getInstance("EC").generatePublic(ECPublicKeySpec(ECPoint(x, y), spec)) as ECPublicKey
    }

    private fun BigInteger.fixed(): ByteArray {
        val raw = toByteArray()
        return if (raw.size >= 32) raw.copyOfRange(raw.size - 32, raw.size) else ByteArray(32 - raw.size) + raw
    }

    fun shared(own: PrivateKey, theirs: ECPublicKey): ByteArray =
        KeyAgreement.getInstance("ECDH").run { init(own); doPhase(theirs, true); generateSecret() }

    data class Wrapped(val publicKey: String, val wrapped: String)

    fun wrap(bundle: KeyBundle, devicePublic: ByteArray, secret: ByteArray, info: String): Wrapped {
        val pair = newKeyPair()
        val own = encodePublic(pair.public as ECPublicKey)
        val key = wrapKey(shared(pair.private, decodePublic(devicePublic)), secret, devicePublic, own, info)
        val nonce = random(NONCE)
        val plain = Json.encodeToString(KeyBundle.serializer(), bundle).toByteArray()
        return Wrapped(own.b64u(), "${nonce.b64u()}.${gcmSeal(key, nonce, info.toByteArray(), plain).b64u()}")
    }

    fun wrapKey(shared: ByteArray, secret: ByteArray, devicePublic: ByteArray, phonePublic: ByteArray, info: String): ByteArray =
        hkdf(shared + secret, MessageDigest.getInstance("SHA-256").digest(devicePublic + phonePublic), info.toByteArray())
}

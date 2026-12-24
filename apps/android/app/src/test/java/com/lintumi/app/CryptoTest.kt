package com.lintumi.app

import com.lintumi.app.crypto.Crypto
import com.lintumi.app.crypto.KeyBundle
import com.lintumi.app.crypto.b64u
import com.lintumi.app.crypto.unb64u
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
import org.junit.Test
import java.security.GeneralSecurityException
import java.security.interfaces.ECPublicKey

class CryptoTest {
    @Test fun sealsAndOpensAcrossEpochs() {
        val first = KeyBundle.create()
        val old = Crypto.seal(first, "message", "id1", "olá".toByteArray())
        val next = first.rotated()
        assertEquals("olá", Crypto.open(next, "message", "id1", old).decodeToString())
        assertThrows(GeneralSecurityException::class.java) { Crypto.open(next, "message", "id2", old) }
        assertThrows(GeneralSecurityException::class.java) { Crypto.open(next, "contact", "id1", old) }
        assertEquals(Crypto.id(first, "conv|x"), Crypto.id(next, "conv|x"))
    }

    @Test fun wrapsForALinkedDevice() {
        val device = Crypto.newKeyPair()
        val public = Crypto.encodePublic(device.public as ECPublicKey)
        val secret = Crypto.random(32)
        val info = "lintumi/v1/pair|p1"
        val out = Crypto.wrap(KeyBundle.create(), public, secret, info)
        val phone = out.publicKey.unb64u()
        val shared = Crypto.shared(device.private, Crypto.decodePublic(phone))
        val (nonce, sealed) = out.wrapped.split('.').map { it.unb64u() }
        val open = { s: ByteArray -> Crypto.gcmOpen(Crypto.wrapKey(shared, s, public, phone, info), nonce, info.toByteArray(), sealed) }
        assert(open(secret).decodeToString().contains("convKey"))
        assertThrows(GeneralSecurityException::class.java) { open(Crypto.random(32)) }
    }

    @Test fun publicKeysRoundTripAndMustBeOnTheCurve() {
        val bytes = Crypto.encodePublic(Crypto.newKeyPair().public as ECPublicKey)
        assertArrayEquals(bytes, Crypto.encodePublic(Crypto.decodePublic(bytes.b64u().unb64u())))
        bytes[64] = (bytes[64] + 1).toByte()
        assertThrows(GeneralSecurityException::class.java) { Crypto.decodePublic(bytes) }
    }
}

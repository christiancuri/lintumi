package com.lintumi.app

import com.lintumi.app.crypto.Crypto
import com.lintumi.app.crypto.KeyBundle
import com.lintumi.app.crypto.b64u
import com.lintumi.app.crypto.unb64u
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import org.junit.Assert.assertEquals
import org.junit.Test
import java.io.File

/** The same file the web and the Mac are tested with. */
class CryptoVectorsTest {
    private val vectors = Json.parseToJsonElement(File("../../../packages/common/vectors/crypto.json").readText()).jsonObject
    private val bundle = Json.decodeFromJsonElement(KeyBundle.serializer(), vectors.getValue("bundle"))
    private fun JsonObject.text(key: String) = getValue(key).jsonPrimitive.content

    @Test fun envelopes() {
        for (case in vectors.getValue("envelopes").jsonArray.map { it.jsonObject }) {
            val at = bundle.copy(epoch = case.text("epoch").toInt())
            val sealed = Crypto.seal(at, case.text("kind"), case.text("id"), case.text("plaintext").toByteArray(), case.text("nonce").unb64u())
            assertEquals(case.text("envelope"), sealed)
            assertEquals(case.text("plaintext"), Crypto.open(bundle, case.text("kind"), case.text("id"), sealed).decodeToString())
        }
    }

    @Test fun attachments() {
        for (case in vectors.getValue("attachments").jsonArray.map { it.jsonObject }) {
            val plain = Crypto.openFile(bundle, case.text("epoch").toInt(), case.text("id"), case.text("body").unb64u())
            assertEquals(case.text("plaintext"), plain.b64u())
        }
    }

    @Test fun ids() {
        for (case in vectors.getValue("ids").jsonObject.getValue("cases").jsonArray.map { it.jsonObject }) {
            assertEquals(case.text("id"), Crypto.id(bundle, case.text("text")))
            if (case.text("kind") == "sim") assertEquals(case.text("text"), Crypto.simText(case.text("installId"), case.text("subscriptionId").toInt()))
            if (case.text("kind") == "conversation") {
                assertEquals(case.text("text"), Crypto.conversationText(case.getValue("addresses").jsonArray.map { it.jsonPrimitive.content }))
            }
        }
    }

    @Test fun wraps() {
        for (name in listOf("pairing", "rotation")) {
            val case = vectors.getValue(name).jsonObject
            val info = case.text("info")
            val key = Crypto.wrapKey(
                case.text("sharedX").unb64u(), case.text("secret").unb64u(), case.text("devicePublicKey").unb64u(), case.text("phonePublicKey").unb64u(), info,
            )
            assertEquals(case.text("key"), key.b64u())
            val sealed = Crypto.gcmSeal(key, case.text("nonce").unb64u(), info.toByteArray(), case.text("bundleJson").toByteArray())
            assertEquals(case.text("wrapped"), "${case.text("nonce")}.${sealed.b64u()}")
            assertEquals(case.text("bundleJson"), Json.encodeToString(KeyBundle.serializer(), Json.decodeFromString(KeyBundle.serializer(), case.text("bundleJson"))))
        }
    }
}

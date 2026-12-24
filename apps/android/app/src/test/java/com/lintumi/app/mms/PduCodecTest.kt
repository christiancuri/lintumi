package com.lintumi.app.mms

import com.lintumi.app.mms.PduEncoder.multipartRelated
import com.lintumi.app.mms.PduEncoder.parts
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Test
import java.util.Base64
import kotlin.random.Random

class PduCodecTest {
    private val now = 1_800_000_000L

    private fun hex(text: String) = text.filterNot(Char::isWhitespace).chunked(2).map { it.toInt(16).toByte() }.toByteArray()
    private fun ascii(text: String) = text.toByteArray().joinToString("") { "%02x".format(it) }

    // Laid out byte by byte, not with our own encoder, so an error shared by both sides shows up.
    private val notification = hex(
        "8c82 98" + ascii("T1a2b3c") + "00 8d92" +
            "89 19 80" + ascii("+15550100001/TYPE=PLMN") + "00".padEnd(2, '0') +
            "8a80 8e03 01f400 88 05 81 03 03f480" +
            "83" + ascii("http://mmsc.example/m?id=abc") + "00",
    )

    @Test
    fun readsNotification() {
        // From: 1 token + 22 characters + 1 terminator.
        val pdu = notification.copyOf().also { it[it.indexOf(0x89.toByte()) + 1] = 24 }
        assertEquals(
            NotificationInd("T1a2b3c", "http://mmsc.example/m?id=abc", "+15550100001", null, 128_000, now + 259_200),
            PduDecoder.decode(pdu, now),
        )
    }

    @Test
    fun wrongFromLengthStillReads() {
        assertEquals("+15550100001", (PduDecoder.decode(notification, now) as NotificationInd).from)
    }

    @Test
    fun hiddenSenderAndEncodedSubject() {
        val pdu = hex("8c82 98 5400 8d90 89 0181 96 07 ea" + "4f6cc3a1" + "00".repeat(1) + "00".repeat(0)) +
            hex("83" + ascii("https://m.example/1") + "00")
        // The declared length (7) is one too many on purpose.
        val read = PduDecoder.decode(pdu, now) as NotificationInd
        assertNull(read.from)
        assertEquals("Ol\u00e1", read.subject)
        assertNull(read.expiresAt)
    }

    @Test
    fun refusesNotificationThatCannotBeDownloaded() {
        assertNull(PduDecoder.decode(hex("8c82 985400 8d92 83" + ascii("file:///data/x") + "00"), now))
        assertNull(PduDecoder.decode(hex("8c82 985400 8d92"), now))
        assertNull(PduDecoder.decode(hex("8c82 8d92 83" + ascii("http://m.example/1") + "00"), now))
    }

    private fun retrieveConf(vararg part: MmsPart, extra: WapWriter.() -> Unit = {}) = WapWriter().apply {
        header(Pdu.MESSAGE_TYPE).byte(Pdu.TYPE_RETRIEVE_CONF)
        header(Pdu.TRANSACTION_ID).text("T9")
        header(Pdu.MMS_VERSION).shortInteger(Pdu.VERSION_1_2)
        header(Pdu.MESSAGE_ID).text("msg-1@example")
        header(Pdu.DATE).longInteger(now)
        header(Pdu.FROM).sized { byte(Pdu.ADDRESS_PRESENT).encodedString("+15550100001/TYPE=PLMN") }
        header(Pdu.TO).encodedString("+15550100002/TYPE=PLMN")
        header(Pdu.TO).encodedString("+15550100003/TYPE=PLMN")
        header(Pdu.CC).encodedString("friend@example.com")
        extra()
        header(Pdu.CONTENT_TYPE).multipartRelated(part.toList())
    }.toByteArray()

    private val smil = MmsPart(Pdu.SMIL, "<smil/>".toByteArray(), contentId = "smil", contentLocation = "smil.xml")
    private val photo = MmsPart("image/jpeg", ByteArray(5000) { it.toByte() }, name = "photo.jpg", contentId = "p1", contentLocation = "photo.jpg")

    @Test
    fun readsRetrieveConf() {
        val text = MmsPart(Pdu.TEXT_PLAIN, "Ol\u00e1 \ud83d\udc26".toByteArray(), MmsCharsets.UTF_8, "text.txt")
        val pdu = PduDecoder.decode(retrieveConf(smil, text, photo) { header(Pdu.SUBJECT).encodedString("F\u00e9rias") }) as RetrieveConf
        assertEquals("msg-1@example", pdu.messageId)
        assertEquals("T9", pdu.transactionId)
        assertEquals("+15550100001", pdu.from)
        assertEquals(listOf("+15550100002", "+15550100003"), pdu.to)
        assertEquals(listOf("friend@example.com"), pdu.cc)
        assertEquals("F\u00e9rias", pdu.subject)
        assertEquals(now, pdu.sentAt)
        assertEquals(Pdu.MULTIPART_RELATED, pdu.contentType)
        assertEquals(listOf(Pdu.SMIL, Pdu.TEXT_PLAIN, "image/jpeg"), pdu.parts.map { it.mime })
        assertEquals("Ol\u00e1 \ud83d\udc26", pdu.parts[1].text)
        assertEquals("p1", pdu.parts[2].contentId)
        assertEquals("photo.jpg", pdu.parts[2].name)
        assertArrayEquals(photo.data, pdu.parts[2].data)
    }

    @Test
    fun readsTextInItsCharset() {
        fun text(data: ByteArray, charset: Int?) =
            (PduDecoder.decode(retrieveConf(MmsPart(Pdu.TEXT_PLAIN, data, charset))) as RetrieveConf).parts.single().text
        val word = "a\u00e7\u00e3o"
        assertEquals(word, text(word.toByteArray(Charsets.ISO_8859_1), 4))
        assertEquals(word, text(word.toByteArray(Charsets.UTF_16BE), 1000))
        assertEquals(word, text(word.toByteArray(Charsets.UTF_16LE), 1014))
        assertEquals("UTF-8 labelled as ASCII", word, text(word.toByteArray(), 3))
        assertEquals("no charset, not UTF-8", word, text(word.toByteArray(Charsets.ISO_8859_1), null))
        assertEquals("unknown charset", word, text(word.toByteArray(), 9999))
    }

    @Test
    fun readsWideSubject() {
        val subject = "a\u00e7\u00e3o"
        val pdu = retrieveConf(smil) {
            header(Pdu.SUBJECT).sized { longInteger(1000).bytes(subject.toByteArray(Charsets.UTF_16BE)).byte(0).byte(0) }
        }
        assertEquals(subject, (PduDecoder.decode(pdu) as RetrieveConf).subject)
    }

    @Test
    fun decodesTransferEncodings() {
        fun part(encoding: String, data: ByteArray): MmsPart {
            val headers = WapWriter().contentType(Pdu.TEXT_PLAIN).text("Content-Transfer-Encoding").text(encoding).toByteArray()
            val pdu = WapWriter().apply {
                header(Pdu.MESSAGE_TYPE).byte(Pdu.TYPE_RETRIEVE_CONF)
                header(Pdu.CONTENT_TYPE).contentType("application/vnd.wap.multipart.mixed")
                uintvar(1).uintvar(headers.size).uintvar(data.size).bytes(headers).bytes(data)
            }.toByteArray()
            return (PduDecoder.decode(pdu) as RetrieveConf).parts.single()
        }
        assertEquals("hello", part("base64", Base64.getEncoder().encode("hello".toByteArray())).text)
        assertEquals("a\u00e7=b", part("Quoted-Printable", "a=C3=A7=\r\n=3Db".toByteArray()).text)
        assertEquals("100% =ZZ =", part("quoted-printable", "100% =ZZ =".toByteArray()).text)
    }

    @Test
    fun alternativeGivesOnePart() {
        val inner = WapWriter().apply {
            parts(listOf(MmsPart("text/html", "<b>x</b>".toByteArray()), MmsPart(Pdu.TEXT_PLAIN, "x".toByteArray())))
        }.toByteArray()
        val pdu = PduDecoder.decode(retrieveConf(MmsPart(Pdu.MULTIPART_ALTERNATIVE, inner), photo)) as RetrieveConf
        assertEquals(listOf(Pdu.TEXT_PLAIN, "image/jpeg"), pdu.parts.map { it.mime })
    }

    @Test
    fun unknownHeadersAreSkipped() {
        val pdu = retrieveConf(photo) {
            header(0xB7).text("app")
            header(0xA0).sized { shortInteger(1).encodedString("+15550100009/TYPE=PLMN") }
            header(0xBA).byte(0x85)
            text("X-Custom").text("value")
        }
        assertEquals(1, (PduDecoder.decode(pdu) as RetrieveConf).parts.size)
    }

    @Test
    fun readsErrorWithoutBody() {
        val pdu = PduDecoder.decode(hex("8c84 8d92 85 04 6b49d200 99e2")) as RetrieveConf
        assertEquals(0xE2, pdu.retrieveStatus)
    }

    @Test
    fun readsSendConf() {
        assertEquals(SendConf(0x80, "id1"), PduDecoder.decode(hex("8c81 985400 8d92 9280 8b" + ascii("id1") + "00")))
        assertEquals(SendConf(0xE1, null), PduDecoder.decode(hex("8c81 985400 8d92 92e1")))
    }

    @Test
    fun writesSendReq() {
        val body = MmsPart(Pdu.TEXT_PLAIN, "Oi".toByteArray(), MmsCharsets.UTF_8, "t.txt", "t", "t.txt")
        val sent = PduEncoder.encode(SendReq("T5", now, listOf("+1 (555) 010-0001", "a@example.com"), listOf(smil, body)))
        val start = hex(
            "8c80 98" + ascii("T5") + "00 8d92 85046b49d200 890181" +
                "97 18 ea" + ascii("+15550100001/TYPE=PLMN") + "00" +
                "97 0f ea" + ascii("a@example.com") + "00" +
                "8a80 8805 81 03 093a80 8f81 8681 9081 84",
        )
        assertArrayEquals(start, sent.copyOf(start.size))
        // Same body layout as M-Retrieve.conf, so the decoder can read it back.
        val asReceived = sent.copyOf().also { it[1] = Pdu.TYPE_RETRIEVE_CONF.toByte() }
        val read = PduDecoder.decode(asReceived) as RetrieveConf
        assertEquals(listOf("+15550100001", "a@example.com"), read.to)
        assertNull(read.from)
        assertEquals(listOf("smil", "t"), read.parts.map { it.contentId })
        assertEquals("Oi", read.parts[1].text)
    }

    @Test
    fun writesNotifyResp() {
        assertArrayEquals(hex("8c83 98" + ascii("T5") + "00 8d92 9581"), PduEncoder.encodeNotifyResp("T5"))
    }

    @Test
    fun numbersSurviveTheTrip() {
        for (value in listOf(0, 1, 127, 128, 16_383, 16_384, 2_097_151, 2_097_152, 300_000_000, Int.MAX_VALUE)) {
            assertEquals(value, WapReader(WapWriter().uintvar(value).toByteArray()).uintvar())
            assertEquals(value.toLong(), WapReader(WapWriter().integer(value.toLong()).toByteArray()).integer())
            assertEquals(value, WapReader(WapWriter().valueLength(value).toByteArray()).valueLength())
        }
    }

    @Test
    fun aCutMessageIsNeverAccepted() {
        val whole = retrieveConf(smil, photo)
        assertNotNull(PduDecoder.decode(whole))
        for (length in whole.indices) assertNull("cut at $length", PduDecoder.decode(whole.copyOf(length)))
    }

    @Test
    fun hugeLengthsAreRefused() {
        val head = "8c84 8d92 84 a3"
        assertNull(PduDecoder.decode(hex("$head 87ffffff7f")))
        assertNull(PduDecoder.decode(hex("$head 01 03 87ffffff7f 83 0000")))
        assertNull(PduDecoder.decode(hex("$head 01 ffffffffff7f 01 83")))
        assertNull(PduDecoder.decode(hex("8c82 98 5400 88 1f 87ffffff7f 80")))
        assertNull(PduDecoder.decode(ByteArray(0)))
        assertNull(PduDecoder.decode(ByteArray(PduDecoder.MAX_PDU_BYTES + 1)))
    }

    @Test
    fun deepNestingIsRefused() {
        var data = WapWriter().apply { parts(listOf(photo)) }.toByteArray()
        repeat(50) { data = WapWriter().apply { parts(listOf(MmsPart("application/vnd.wap.multipart.mixed", data))) }.toByteArray() }
        assertNull(PduDecoder.decode(hex("8c84 8d92 84 a3") + data))
    }

    @Test
    fun garbageNeverThrows() {
        val random = Random(20261224)
        repeat(100_000) { PduDecoder.decode(random.nextBytes(random.nextInt(200))) }
        for (type in listOf(0x81, 0x82, 0x84)) repeat(100_000) {
            PduDecoder.decode(byteArrayOf(0x8c.toByte(), type.toByte()) + random.nextBytes(random.nextInt(200)))
        }
        val valid = listOf(notification, retrieveConf(smil, MmsPart(Pdu.TEXT_PLAIN, "text".toByteArray(), 106)))
        repeat(200_000) {
            val pdu = valid[it % valid.size].copyOf()
            repeat(random.nextInt(1, 6)) { pdu[random.nextInt(pdu.size)] = random.nextInt().toByte() }
            PduDecoder.decode(pdu)
        }
    }
}

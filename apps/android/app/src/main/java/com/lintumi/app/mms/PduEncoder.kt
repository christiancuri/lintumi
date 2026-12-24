package com.lintumi.app.mms

import java.io.ByteArrayOutputStream

internal object PduEncoder {
    private const val EXPIRY_SECONDS = 7L * 24 * 60 * 60
    private val phoneNumber = Regex("[+]?[0-9*#]+")
    private val phonePunctuation = Regex("[\\s().-]")

    fun encode(message: SendReq): ByteArray = WapWriter().apply {
        header(Pdu.MESSAGE_TYPE).byte(Pdu.TYPE_SEND_REQ)
        header(Pdu.TRANSACTION_ID).text(message.transactionId)
        header(Pdu.MMS_VERSION).shortInteger(Pdu.VERSION_1_2)
        header(Pdu.DATE).longInteger(message.sentAt)
        // The MMSC fills in our number.
        header(Pdu.FROM).valueLength(1).byte(Pdu.INSERT_ADDRESS)
        message.to.forEach { header(Pdu.TO).encodedString(wireAddress(it)) }
        header(Pdu.MESSAGE_CLASS).byte(Pdu.CLASS_PERSONAL)
        header(Pdu.EXPIRY).sized { byte(Pdu.RELATIVE_TIME).longInteger(EXPIRY_SECONDS) }
        header(Pdu.PRIORITY).byte(Pdu.PRIORITY_NORMAL)
        header(Pdu.DELIVERY_REPORT).byte(Pdu.NO)
        header(Pdu.READ_REPORT).byte(Pdu.NO)
        header(Pdu.CONTENT_TYPE).multipartRelated(message.parts)
    }.toByteArray()

    fun encodeNotifyResp(transactionId: String): ByteArray = WapWriter().apply {
        header(Pdu.MESSAGE_TYPE).byte(Pdu.TYPE_NOTIFYRESP_IND)
        header(Pdu.TRANSACTION_ID).text(transactionId)
        header(Pdu.MMS_VERSION).shortInteger(Pdu.VERSION_1_2)
        header(Pdu.STATUS).byte(Pdu.STATUS_RETRIEVED)
    }.toByteArray()

    /** Phone numbers lose their punctuation and gain the type suffix; e-mail addresses stay as they are. */
    private fun wireAddress(address: String): String {
        val compact = address.replace(phonePunctuation, "")
        return if (phoneNumber.matches(compact)) "$compact/TYPE=PLMN" else address.trim()
    }

    fun WapWriter.multipartRelated(parts: List<MmsPart>) {
        val first = parts.firstOrNull()
        sized {
            contentType(Pdu.MULTIPART_RELATED)
            if (first?.contentId != null) byte(0x8A).text("<${first.contentId}>")
            if (first != null) byte(0x89).text(first.mime)
        }
        parts(parts)
    }

    fun WapWriter.parts(parts: List<MmsPart>) {
        uintvar(parts.size)
        for (part in parts) {
            val headers = WapWriter().apply {
                sized {
                    contentType(part.mime)
                    part.name?.let { byte(0x85).text(it) }
                    part.charset?.let { byte(0x81).integer(it.toLong()) }
                }
                part.contentId?.let { byte(0xC0).quoted("<$it>") }
                part.contentLocation?.let { byte(0x8E).text(it) }
            }.toByteArray()
            uintvar(headers.size)
            uintvar(part.data.size)
            bytes(headers)
            bytes(part.data)
        }
    }
}

/** Writes WSP primitives. */
internal class WapWriter {
    private val out = ByteArrayOutputStream()

    fun toByteArray(): ByteArray = out.toByteArray()

    fun byte(value: Int) = apply { out.write(value) }
    fun header(field: Int) = byte(field)
    fun bytes(value: ByteArray) = apply { out.write(value, 0, value.size) }
    fun shortInteger(value: Int) = byte(value or 0x80)

    fun longInteger(value: Long) = apply {
        val size = ((64 - value.countLeadingZeroBits() + 7) / 8).coerceAtLeast(1)
        byte(size)
        for (i in size - 1 downTo 0) byte((value ushr (8 * i)).toInt() and 0xFF)
    }

    fun integer(value: Long) = if (value < 0x80) shortInteger(value.toInt()) else longInteger(value)

    fun uintvar(value: Int) = apply {
        for (shift in 28 downTo 7 step 7) if (value ushr shift != 0) byte((value ushr shift and 0x7F) or 0x80)
        byte(value and 0x7F)
    }

    fun valueLength(value: Int) = apply { if (value < 31) byte(value) else byte(31).uintvar(value) }

    fun text(value: String) = apply {
        // A zero inside would end the string early and let the rest pass as headers.
        val encoded = value.replace("\u0000", "").toByteArray()
        if (encoded.isNotEmpty() && (encoded[0].toInt() and 0xFF) >= 0x7F) byte(0x7F)
        bytes(encoded).byte(0)
    }

    fun quoted(value: String) = byte('"'.code).bytes(value.replace("\u0000", "").toByteArray()).byte(0)

    fun encodedString(value: String) = sized { shortInteger(MmsCharsets.UTF_8).text(value) }

    fun contentType(mime: String) = apply {
        val code = Pdu.contentTypes.indexOf(mime)
        if (code >= 0) shortInteger(code) else text(mime)
    }

    /** Writes [content] with its length in front. */
    fun sized(content: WapWriter.() -> Unit) = apply {
        val value = WapWriter().apply(content).toByteArray()
        valueLength(value.size).bytes(value)
    }
}

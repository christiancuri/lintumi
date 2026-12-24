package com.lintumi.app.mms

import java.util.Base64

internal class PduException(message: String) : Exception(message)

/** Decodes PDUs from the network. They are hostile input: every read is bounded and garbage gives null. */
internal object PduDecoder {
    const val MAX_PDU_BYTES = 10 * 1024 * 1024
    private const val MAX_PARTS = 250
    private const val MAX_ADDRESSES = 500
    private const val MAX_DEPTH = 3

    /** Null for anything malformed or of a type this app does not use. [now] is in seconds. */
    fun decode(bytes: ByteArray, now: Long = System.currentTimeMillis() / 1000): MmsPdu? {
        if (bytes.isEmpty() || bytes.size > MAX_PDU_BYTES) return null
        return try {
            read(WapReader(bytes), now)
        } catch (_: PduException) {
            null
        }
    }

    private class Headers {
        var type = 0
        var transactionId: String? = null
        var messageId: String? = null
        var contentLocation: String? = null
        var from: String? = null
        val to = mutableListOf<String>()
        val cc = mutableListOf<String>()
        var subject: String? = null
        var date: Long? = null
        var size: Long? = null
        var expiresAt: Long? = null
        var responseStatus: Int? = null
        var retrieveStatus: Int? = null
        var contentType: ContentType? = null
    }

    private fun read(reader: WapReader, now: Long): MmsPdu? {
        val h = Headers()
        while (h.contentType == null && reader.remaining > 0) readHeader(reader, h, now)
        return when (h.type) {
            Pdu.TYPE_NOTIFICATION_IND -> NotificationInd(
                transactionId = h.transactionId ?: return null,
                contentLocation = h.contentLocation?.takeIf(::isHttp) ?: return null,
                from = h.from,
                subject = h.subject,
                size = h.size,
                expiresAt = h.expiresAt,
            )
            Pdu.TYPE_RETRIEVE_CONF -> {
                val status = h.retrieveStatus
                val type = h.contentType
                // An error answer has no body.
                if (type == null && (status == null || status == Pdu.STATUS_OK)) return null
                RetrieveConf(
                    messageId = h.messageId,
                    transactionId = h.transactionId,
                    from = h.from,
                    to = h.to,
                    cc = h.cc,
                    subject = h.subject,
                    sentAt = h.date,
                    retrieveStatus = status,
                    contentType = type?.mime.orEmpty(),
                    parts = if (type == null || status != null && status != Pdu.STATUS_OK) emptyList() else readBody(reader, type),
                )
            }
            Pdu.TYPE_SEND_CONF -> SendConf(h.responseStatus, h.messageId)
            else -> null
        }
    }

    private fun isHttp(url: String) =
        url.startsWith("http://", ignoreCase = true) || url.startsWith("https://", ignoreCase = true)

    private fun readHeader(reader: WapReader, h: Headers, now: Long) {
        if (reader.peek() < 0x80) {
            reader.text()
            reader.skipValue()
            return
        }
        when (reader.byte()) {
            Pdu.MESSAGE_TYPE -> h.type = reader.byte()
            Pdu.TRANSACTION_ID -> h.transactionId = reader.text().ifEmpty { null }
            Pdu.MESSAGE_ID -> h.messageId = reader.text().ifEmpty { null }
            Pdu.CONTENT_LOCATION -> h.contentLocation = reader.text().ifEmpty { null }
            Pdu.SUBJECT -> h.subject = reader.encodedString().ifBlank { null }
            Pdu.TO -> addAddress(h.to, reader.encodedString())
            Pdu.CC -> addAddress(h.cc, reader.encodedString())
            Pdu.DATE -> h.date = reader.integer()
            Pdu.MESSAGE_SIZE -> h.size = reader.integer()
            Pdu.RESPONSE_STATUS -> h.responseStatus = reader.byte()
            Pdu.RETRIEVE_STATUS -> h.retrieveStatus = reader.byte()
            Pdu.FROM -> h.from = readFrom(reader)
            Pdu.EXPIRY -> h.expiresAt = readExpiry(reader.slice(reader.valueLength()), now)
            Pdu.CONTENT_TYPE -> h.contentType = readContentType(reader)
            else -> reader.skipValue()
        }
    }

    private fun addAddress(list: MutableList<String>, value: String) {
        val address = plainAddress(value) ?: return
        if (list.size >= MAX_ADDRESSES) throw PduException("too many addresses")
        list += address
    }

    private fun readFrom(reader: WapReader): String? {
        val length = reader.valueLength()
        if (length == 0) return null
        if (reader.peek() != Pdu.ADDRESS_PRESENT) {
            reader.slice(length)
            return null
        }
        reader.byte()
        return plainAddress(reader.encodedString())
    }

    private fun readExpiry(reader: WapReader, now: Long): Long {
        val relative = reader.byte() == Pdu.RELATIVE_TIME
        val value = reader.integer()
        // A century is enough for any expiry and keeps the sum from overflowing.
        return if (relative) now + value.coerceIn(0, 100L * 365 * 86_400) else value
    }

    /** "+551155500118/TYPE=PLMN" to "+551155500118". */
    private fun plainAddress(value: String): String? {
        val slash = value.indexOf('/')
        return (if (slash > 0) value.substring(0, slash) else value).trim().ifEmpty { null }
    }

    private class ContentType(val mime: String, val charset: Int?, val name: String?)

    private fun readContentType(reader: WapReader): ContentType {
        val first = reader.peek()
        if (first >= 0x20) return ContentType(readMediaType(reader), null, null)
        val value = reader.slice(reader.valueLength())
        val mime = readMediaType(value)
        var charset: Int? = null
        var name: String? = null
        try {
            while (value.remaining > 0) {
                if (value.peek() < 0x80) {
                    val key = value.text()
                    if (key.equals("charset", ignoreCase = true) && value.isText()) {
                        charset = MmsCharsets.numberOf(value.text())
                    } else if (key.equals("name", ignoreCase = true) && value.isText()) {
                        name = value.text()
                    } else {
                        value.skipValue()
                    }
                    continue
                }
                when (value.byte()) {
                    0x81 -> charset = if (value.isText()) {
                        MmsCharsets.numberOf(value.text())
                    } else {
                        value.integer().takeIf { it in 1..0xFFFF }?.toInt()
                    }
                    0x85, 0x97 -> name = value.text()
                    0x86, 0x98 -> name = name ?: value.text()
                    else -> value.skipValue()
                }
            }
        } catch (_: PduException) {
            // Broken parameters stay inside the slice; the type itself is known.
        }
        return ContentType(mime, charset, name)
    }

    private fun readMediaType(reader: WapReader): String {
        val raw = if (reader.isText()) {
            reader.text()
        } else {
            Pdu.contentTypes.getOrNull(reader.integer().coerceIn(0, Int.MAX_VALUE.toLong()).toInt())
        }
        return raw?.substringBefore(';')?.trim()?.lowercase()?.takeIf { it.length in 3..100 && '/' in it }
            ?: "application/octet-stream"
    }

    private fun isMultipart(mime: String) =
        mime.startsWith("application/vnd.wap.multipart.") || mime.startsWith("multipart/")

    private fun readBody(reader: WapReader, type: ContentType): List<MmsPart> {
        if (isMultipart(type.mime)) return readParts(reader, 0)
        val data = reader.bytes(reader.remaining)
        return if (data.isEmpty()) emptyList() else listOf(MmsPart(type.mime, data, type.charset, type.name))
    }

    private fun readParts(reader: WapReader, depth: Int): List<MmsPart> {
        if (depth > MAX_DEPTH) throw PduException("nested too deep")
        val count = reader.uintvar()
        if (count > MAX_PARTS) throw PduException("too many parts")
        val parts = mutableListOf<MmsPart>()
        repeat(count) {
            val headerLength = reader.uintvar()
            val dataLength = reader.uintvar()
            val headers = reader.slice(headerLength)
            // A body cut short must fail here: accepting it would tell the MMSC to drop its copy.
            val data = reader.slice(dataLength)
            val type = readContentType(headers)
            if (isMultipart(type.mime)) {
                val children = readParts(data, depth + 1)
                parts += if (type.mime.endsWith("alternative")) {
                    listOfNotNull(children.firstOrNull { it.mime == Pdu.TEXT_PLAIN } ?: children.firstOrNull())
                } else {
                    children
                }
            } else {
                parts += readPart(headers, data, type)
            }
            if (parts.size > MAX_PARTS) throw PduException("too many parts")
        }
        return parts
    }

    private fun readPart(headers: WapReader, data: WapReader, type: ContentType): MmsPart {
        var id: String? = null
        var location: String? = null
        var fileName: String? = null
        var encoding: String? = null
        try {
            while (headers.remaining > 0) {
                if (headers.peek() < 0x80) {
                    val key = headers.text().lowercase()
                    if (!headers.isText()) {
                        headers.skipValue()
                        continue
                    }
                    val value = headers.text()
                    when (key) {
                        "content-transfer-encoding" -> encoding = value
                        "content-id" -> id = value
                        "content-location" -> location = value
                    }
                    continue
                }
                when (headers.byte()) {
                    0x8E -> location = headers.text()
                    0xC0 -> id = headers.text()
                    0xC8 -> if (headers.isText()) encoding = headers.text() else headers.skipValue()
                    0xAE, 0xC5 -> fileName = readFileName(headers.slice(headers.valueLength())) ?: fileName
                    else -> headers.skipValue()
                }
            }
        } catch (_: PduException) {
            // The data has its own length, so odd part headers do not cost us the content.
        }
        return MmsPart(
            mime = if (type.mime == "image/jpg") "image/jpeg" else type.mime,
            data = decodeTransfer(data.bytes(data.remaining), encoding),
            charset = type.charset,
            name = type.name ?: fileName,
            contentId = id?.removeSurrounding("<", ">")?.ifEmpty { null },
            contentLocation = location?.ifEmpty { null },
        )
    }

    private fun readFileName(reader: WapReader): String? {
        if (reader.isText()) reader.text() else reader.byte()
        while (reader.remaining > 0) {
            if (reader.peek() < 0x80) {
                reader.text()
                reader.skipValue()
            } else {
                val param = reader.byte()
                if (param == 0x86 || param == 0x98) return reader.text().ifEmpty { null }
                reader.skipValue()
            }
        }
        return null
    }

    private fun decodeTransfer(data: ByteArray, encoding: String?): ByteArray = when (encoding?.trim()?.lowercase()) {
        "base64" -> try {
            Base64.getMimeDecoder().decode(data)
        } catch (_: IllegalArgumentException) {
            data
        }
        "quoted-printable" -> quotedPrintable(data)
        else -> data
    }

    private fun quotedPrintable(data: ByteArray): ByteArray {
        val out = ByteArray(data.size)
        var size = 0
        var i = 0
        while (i < data.size) {
            val high = data.hex(i + 1)
            val low = data.hex(i + 2)
            when {
                data[i] != '='.code.toByte() -> out[size++] = data[i++]
                high >= 0 && low >= 0 -> {
                    out[size++] = (high * 16 + low).toByte()
                    i += 3
                }
                // A soft line break.
                data.getOrNull(i + 1) == '\r'.code.toByte() && data.getOrNull(i + 2) == '\n'.code.toByte() -> i += 3
                data.getOrNull(i + 1) == '\n'.code.toByte() -> i += 2
                else -> out[size++] = data[i++]
            }
        }
        return out.copyOf(size)
    }

    private fun ByteArray.hex(index: Int): Int = getOrNull(index)?.let { Character.digit(it.toInt(), 16) } ?: -1
}

/** Reads WSP primitives between [position] and [end]; throws [PduException] rather than read past the end. */
internal class WapReader(private val source: ByteArray, private var position: Int = 0, private val end: Int = source.size) {
    val remaining: Int get() = end - position

    fun peek(): Int {
        if (position >= end) throw PduException("unexpected end")
        return source[position].toInt() and 0xFF
    }

    fun byte(): Int = peek().also { position++ }

    fun bytes(count: Int): ByteArray {
        require(count)
        return source.copyOfRange(position, position + count).also { position += count }
    }

    fun slice(count: Int): WapReader {
        require(count)
        return WapReader(source, position, position + count).also { position += count }
    }

    private fun require(count: Int) {
        if (count < 0 || count > remaining) throw PduException("length out of bounds")
    }

    fun uintvar(): Int {
        var value = 0L
        repeat(5) {
            val next = byte()
            value = (value shl 7) or (next and 0x7F).toLong()
            if (next and 0x80 == 0) {
                if (value > Int.MAX_VALUE) throw PduException("number too large")
                return value.toInt()
            }
        }
        throw PduException("number too long")
    }

    fun valueLength(): Int {
        val first = byte()
        return when {
            first < 31 -> first
            first == 31 -> uintvar()
            else -> throw PduException("not a length")
        }
    }

    fun integer(): Long {
        val first = byte()
        if (first >= 0x80) return (first and 0x7F).toLong()
        if (first > 8) throw PduException("integer too long")
        var value = 0L
        repeat(first) { value = (value shl 8) or byte().toLong() }
        if (value < 0) throw PduException("integer too large")
        return value
    }

    /** True when the next value is a text string (an empty one is a lone zero). */
    fun isText(): Boolean = remaining > 0 && peek().let { it == 0 || it in 0x20..0x7F }

    fun text(): String = MmsCharsets.decode(textBytes(), null)

    private fun textBytes(): ByteArray {
        // 0x7F quotes a first byte above 0x7F, '"' opens a quoted string. Neither is part of the text.
        if (remaining > 0 && (peek() == 0x7F || peek() == '"'.code)) position++
        val start = position
        do {
            val next = byte()
        } while (next != 0)
        return source.copyOfRange(start, position - 1)
    }

    fun encodedString(): String {
        if (isText()) return text()
        val length = valueLength()
        val value = WapReader(source, position, position + length.coerceAtMost(remaining))
        val charset = value.integer().coerceIn(0, 0xFFFF).toInt()
        if (MmsCharsets.isWide(charset)) {
            val bytes = value.bytes(value.remaining)
            position = value.position
            return MmsCharsets.decode(bytes, charset)
        }
        // Some senders get the length wrong; the terminator is what other phones go by.
        position = value.position
        return MmsCharsets.decode(textBytes(), charset)
    }

    /** The first byte of any WSP value tells how long it is. */
    fun skipValue() {
        val first = peek()
        when {
            first >= 0x80 -> position++
            first in 1..31 -> slice(valueLength())
            else -> textBytes()
        }
    }
}

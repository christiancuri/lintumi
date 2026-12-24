package com.lintumi.app.mms

import java.io.ByteArrayOutputStream

/**
 * Drops location, camera, comments and embedded extras from an image without touching its pixels. Null when that is
 * not possible, because the image only looks upright thanks to its metadata or is not laid out as expected: it must
 * then be encoded again.
 */
internal fun withoutMetadata(image: ByteArray, mime: String): ByteArray? = try {
    when (mime) {
        "image/jpeg" -> cleanJpeg(image)
        "image/png" -> cleanPng(image)
        // GIF has no EXIF.
        "image/gif" -> image
        else -> null
    }
} catch (_: IndexOutOfBoundsException) {
    null
}

private fun ByteArray.u8(at: Int) = this[at].toInt() and 0xFF
private fun ByteArray.u16(at: Int) = (u8(at) shl 8) or u8(at + 1)
private fun ByteArray.hasAt(at: Int, text: String) =
    at >= 0 && at + text.length <= size && text.indices.all { u8(at + it) == text[it].code }

private fun cleanJpeg(image: ByteArray): ByteArray? {
    if (image.u16(0) != 0xFFD8) return null
    val out = ByteArrayOutputStream(image.size)
    out.write(image, 0, 2)
    var at = 2
    while (true) {
        if (image.u8(at) != 0xFF) return null
        while (image.u8(at + 1) == 0xFF) at++
        val marker = image.u8(at + 1)
        if (marker == 0xD9) {
            // Phones append more images or a video after the end, with metadata of their own.
            out.write(image, at, 2)
            return out.toByteArray()
        }
        val length = image.u16(at + 2)
        val end = at + 2 + length
        if (length < 2 || end > image.size) return null
        val data = at + 4
        if (marker == 0xE1 && image.hasAt(data, "Exif\u0000") && !isUpright(image, data + 6, end)) return null
        val keep = when (marker) {
            // JFIF and Adobe say how to read the colors, as does the ICC profile.
            0xE0, 0xEE -> true
            0xE2 -> image.hasAt(data, "ICC_PROFILE\u0000")
            in 0xE1..0xEF, 0xFE -> false
            else -> true
        }
        if (keep) out.write(image, at, end - at)
        at = end
        if (marker == 0xDA) {
            // Compressed data runs to the next real marker; zero and restart markers belong to it.
            while (image.u8(at) != 0xFF || image.u8(at + 1).let { it == 0 || it in 0xD0..0xD7 }) at++
            out.write(image, end, at - end)
        }
    }
}

private const val PNG_SIGNATURE = "\u0089PNG\r\n\u001A\n"
private val PNG_PERSONAL = setOf("tEXt", "zTXt", "iTXt", "tIME")

private fun cleanPng(image: ByteArray): ByteArray? {
    if (!image.hasAt(0, PNG_SIGNATURE)) return null
    val out = ByteArrayOutputStream(image.size)
    out.write(image, 0, PNG_SIGNATURE.length)
    var at = PNG_SIGNATURE.length
    while (true) {
        val length = (image.u16(at) shl 16) or image.u16(at + 2)
        // Length, type and checksum surround the data.
        if (length < 0 || length > image.size - at - 12) return null
        val end = at + 12 + length
        val type = String(image, at + 4, 4, Charsets.ISO_8859_1)
        if (type == "eXIf") {
            if (!isUpright(image, at + 8, end - 4)) return null
        } else if (type !in PNG_PERSONAL) {
            out.write(image, at, end - at)
        }
        if (type == "IEND") return out.toByteArray()
        at = end
    }
}

/** Reads the orientation from the EXIF block in [start] until [end]. Anything unclear counts as turned. */
private fun isUpright(image: ByteArray, start: Int, end: Int): Boolean {
    val exif = image.copyOfRange(start, end.coerceAtLeast(start))
    val little = exif.hasAt(0, "II")
    if (!little && !exif.hasAt(0, "MM")) return false
    fun short(at: Int) = if (little) (exif.u8(at + 1) shl 8) or exif.u8(at) else exif.u16(at)
    fun int(at: Int) = if (little) (short(at + 2) shl 16) or short(at) else (short(at) shl 16) or short(at + 2)
    val directory = int(4)
    // Also keeps the sums below from overflowing.
    if (directory < 0 || directory > exif.size) return false
    for (index in 0 until short(directory)) {
        val entry = directory + 2 + index * 12
        if (short(entry) == 0x0112) return short(entry + 8) == 1
    }
    return true
}

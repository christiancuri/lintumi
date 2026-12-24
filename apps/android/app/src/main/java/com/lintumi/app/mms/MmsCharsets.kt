package com.lintumi.app.mms

import java.nio.ByteBuffer
import java.nio.charset.CharacterCodingException
import java.nio.charset.Charset

/** Character sets by IANA MIBenum number, the way MMS names them. */
internal object MmsCharsets {
    const val UTF_8 = 106
    private const val US_ASCII = 3

    private val names = mapOf(
        US_ASCII to "US-ASCII", 4 to "ISO-8859-1", 5 to "ISO-8859-2", 6 to "ISO-8859-3", 7 to "ISO-8859-4",
        8 to "ISO-8859-5", 9 to "ISO-8859-6", 10 to "ISO-8859-7", 11 to "ISO-8859-8", 12 to "ISO-8859-9",
        17 to "Shift_JIS", 18 to "EUC-JP", 37 to "ISO-2022-KR", 38 to "EUC-KR", 39 to "ISO-2022-JP",
        UTF_8 to "UTF-8", 109 to "ISO-8859-13", 111 to "ISO-8859-15", 113 to "GBK", 114 to "GB18030",
        1000 to "UTF-16", 1013 to "UTF-16BE", 1014 to "UTF-16LE", 1015 to "UTF-16", 1017 to "UTF-32",
        2025 to "GB2312", 2026 to "Big5", 2084 to "KOI8-R", 2088 to "KOI8-U", 2101 to "Big5-HKSCS",
        2250 to "windows-1250", 2251 to "windows-1251", 2252 to "windows-1252", 2253 to "windows-1253",
        2254 to "windows-1254", 2255 to "windows-1255", 2256 to "windows-1256", 2257 to "windows-1257",
        2258 to "windows-1258", 2259 to "TIS-620",
    )
    private val numbers = names.entries.associate { (number, name) -> name.lowercase() to number }

    fun numberOf(name: String): Int? = numbers[name.trim().trim('"').lowercase()]

    /** Two or four bytes per character: such text contains zero bytes. */
    fun isWide(charset: Int): Boolean = charset == 1000 || charset in 1013..1015 || charset == 1017

    fun decode(bytes: ByteArray, charset: Int?): String {
        val declared = charset?.takeIf { it != US_ASCII && it != UTF_8 }?.let(names::get)
            ?.let { runCatching { Charset.forName(it) }.getOrNull() }
        val text = if (declared != null) String(bytes, declared) else utf8OrLatin(bytes)
        // SQLite would cut the text at a zero.
        return text.removePrefix("\uFEFF").replace("\u0000", "")
    }

    // Phones often send UTF-8 without saying so, or label it as ASCII.
    private fun utf8OrLatin(bytes: ByteArray): String = try {
        Charsets.UTF_8.newDecoder().decode(ByteBuffer.wrap(bytes)).toString()
    } catch (_: CharacterCodingException) {
        String(bytes, Charsets.ISO_8859_1)
    }
}

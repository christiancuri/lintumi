package com.lintumi.app.mms

import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.awt.image.BufferedImage
import java.io.ByteArrayOutputStream
import java.util.zip.CRC32
import javax.imageio.ImageIO
import kotlin.random.Random

class ImageMetadataTest {
    private val secret = "GPS-SECRET"

    private fun image(format: String): ByteArray {
        val picture = BufferedImage(64, 48, BufferedImage.TYPE_INT_RGB)
        for (x in 0 until 64) for (y in 0 until 48) picture.setRGB(x, y, x * 1000 + y * 77_777)
        return ByteArrayOutputStream().also { ImageIO.write(picture, format, it) }.toByteArray()
    }

    private fun pixels(bytes: ByteArray): IntArray = ImageIO.read(bytes.inputStream()).run { getRGB(0, 0, width, height, null, 0, width) }
    private fun ByteArray.contains(text: String) = String(this, Charsets.ISO_8859_1).contains(text)
    private fun bytes(vararg values: Int) = ByteArray(values.size) { values[it].toByte() }

    /** TIFF block with one or no entry, followed by the secret. */
    private fun tiff(orientation: Int?, little: Boolean): ByteArray {
        fun short(v: Int) = if (little) bytes(v and 0xFF, v shr 8) else bytes(v shr 8, v and 0xFF)
        fun int(v: Int) = if (little) short(v and 0xFFFF) + short(v shr 16) else short(v shr 16) + short(v and 0xFFFF)
        val head = (if (little) "II" else "MM").toByteArray() + short(42) + int(8)
        val entry = if (orientation == null) short(0) else short(1) + short(0x0112) + short(3) + int(1) + short(orientation) + short(0)
        return head + entry + int(0) + secret.toByteArray()
    }

    private fun segment(marker: Int, data: ByteArray) = bytes(0xFF, marker, (data.size + 2) shr 8, (data.size + 2) and 0xFF) + data
    private fun exif(orientation: Int?, little: Boolean = true) = segment(0xE1, "Exif\u0000\u0000".toByteArray() + tiff(orientation, little))
    private fun jpegWith(vararg segments: ByteArray): ByteArray {
        val plain = image("jpg")
        return segments.fold(plain.copyOf(2)) { all, next -> all + next } + plain.drop(2)
    }

    private fun chunk(type: String, data: ByteArray): ByteArray {
        val body = type.toByteArray() + data
        val crc = CRC32().apply { update(body) }.value.toInt()
        fun int(v: Int) = bytes(v ushr 24, v ushr 16 and 0xFF, v ushr 8 and 0xFF, v and 0xFF)
        return int(data.size) + body + int(crc)
    }

    /** After the signature and IHDR. */
    private fun pngWith(vararg chunks: ByteArray): ByteArray {
        val plain = image("png")
        return chunks.fold(plain.copyOf(33)) { all, next -> all + next } + plain.drop(33)
    }

    @Test
    fun jpegLosesMetadataButNoPixel() {
        val icc = segment(0xE2, "ICC_PROFILE\u0000\u0001\u0001profile".toByteArray())
        val dirty = jpegWith(
            exif(1), segment(0xE1, "http://ns.adobe.com/xap/1.0/\u0000$secret".toByteArray()),
            segment(0xE2, "MPF\u0000$secret".toByteArray()), segment(0xED, secret.toByteArray()),
            segment(0xFE, secret.toByteArray()),
        ) + jpegWith(exif(6))
        val clean = checkNotNull(withoutMetadata(dirty, "image/jpeg"))
        assertFalse(clean.contains(secret))
        assertFalse(clean.contains("Exif"))
        assertArrayEquals(image("jpg"), clean)
        assertArrayEquals(pixels(image("jpg")), pixels(clean))
        assertTrue(checkNotNull(withoutMetadata(jpegWith(icc), "image/jpeg")).contains("ICC_PROFILE"))
    }

    @Test
    fun turnedImagesAreLeftToTheEncoder() {
        for (little in listOf(true, false)) {
            for (orientation in 2..8) {
                assertNull(withoutMetadata(jpegWith(exif(orientation, little)), "image/jpeg"))
                assertNull(withoutMetadata(pngWith(chunk("eXIf", tiff(orientation, little))), "image/png"))
            }
            for (orientation in listOf(1, null)) {
                assertNotNull(withoutMetadata(jpegWith(exif(orientation, little)), "image/jpeg"))
                assertNotNull(withoutMetadata(pngWith(chunk("eXIf", tiff(orientation, little))), "image/png"))
            }
        }
        assertNull("unreadable EXIF", withoutMetadata(jpegWith(segment(0xE1, "Exif\u0000\u0000??".toByteArray())), "image/jpeg"))
    }

    @Test
    fun pngLosesMetadataButNoPixel() {
        val dirty = pngWith(chunk("eXIf", tiff(1, false)), chunk("tEXt", "Comment\u0000$secret".toByteArray()), chunk("iTXt", secret.toByteArray())) +
            secret.toByteArray()
        assertArrayEquals(image("png"), withoutMetadata(dirty, "image/png"))
    }

    @Test
    fun wrongTypeIsEncodedAgain() {
        assertNull(withoutMetadata(image("png"), "image/jpeg"))
        assertNull(withoutMetadata(image("jpg"), "image/png"))
        assertEquals(null, withoutMetadata(ByteArray(0), "image/jpeg"))
    }

    @Test
    fun brokenImagesNeverThrow() {
        val random = Random(20261224)
        for ((mime, whole) in listOf("image/jpeg" to jpegWith(exif(1)), "image/png" to pngWith(chunk("eXIf", tiff(1, true))))) {
            for (length in whole.indices) assertNull("$mime cut at $length", withoutMetadata(whole.copyOf(length), mime))
            repeat(50_000) {
                val broken = whole.copyOf()
                repeat(random.nextInt(1, 6)) { broken[random.nextInt(broken.size)] = random.nextInt().toByte() }
                withoutMetadata(broken, mime)
            }
        }
    }
}

package com.lintumi.app.mms

import android.content.ContentResolver
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.ImageDecoder
import android.net.Uri
import androidx.core.graphics.createBitmap
import androidx.core.graphics.scale
import java.io.ByteArrayOutputStream
import java.io.IOException
import kotlin.math.max
import kotlin.math.min
import kotlin.math.roundToInt

/** Reads at most [limit] bytes; null when there is more. */
internal fun ContentResolver.readUpTo(uri: Uri, limit: Int): ByteArray? {
    val input = openInputStream(uri) ?: throw IOException("Could not open the attachment")
    return input.use {
        val out = ByteArrayOutputStream()
        val buffer = ByteArray(16 * 1024)
        var count = it.read(buffer)
        while (count >= 0 && out.size() + count <= limit) {
            out.write(buffer, 0, count)
            count = it.read(buffer)
        }
        if (count < 0) out.toByteArray() else null
    }
}

internal class MmsImages(private val resolver: ContentResolver) {
    /**
     * The image in at most [budget] bytes and without personal metadata: the same pixels when it fits, else a smaller
     * JPEG. Null when it cannot fit.
     */
    fun fit(uri: Uri, mime: String, budget: Int, maxWidth: Int, maxHeight: Int): Pair<String, ByteArray>? {
        if (budget <= 0) return null
        // The limits come for a landscape image; a portrait one may use them turned.
        val maxLong = max(maxWidth, maxHeight)
        val maxShort = min(maxWidth, maxHeight)
        if (mime in SAFE_TYPES) {
            resolver.readUpTo(uri, budget)?.let { original ->
                val size = BitmapFactory.Options().apply { inJustDecodeBounds = true }
                BitmapFactory.decodeByteArray(original, 0, original.size, size)
                val long = max(size.outWidth, size.outHeight)
                val short = min(size.outWidth, size.outHeight)
                if (short > 0 && long <= maxLong && short <= maxShort) {
                    withoutMetadata(original, mime)?.let { return mime to it }
                }
            }
        }
        var bitmap = decode(uri, maxLong, maxShort)
        while (true) {
            for (quality in QUALITIES) {
                val out = ByteArrayOutputStream()
                bitmap.compress(Bitmap.CompressFormat.JPEG, quality, out)
                if (out.size() <= budget) return "image/jpeg" to out.toByteArray()
            }
            if (max(bitmap.width, bitmap.height) < SMALLEST) return null
            bitmap = bitmap.scale((bitmap.width * 0.7f).roundToInt().coerceAtLeast(1), (bitmap.height * 0.7f).roundToInt().coerceAtLeast(1))
        }
    }

    // ImageDecoder also turns the image the way the camera was held.
    private fun decode(uri: Uri, maxLong: Int, maxShort: Int): Bitmap {
        val decoded = ImageDecoder.decodeBitmap(ImageDecoder.createSource(resolver, uri)) { decoder, info, _ ->
            decoder.allocator = ImageDecoder.ALLOCATOR_SOFTWARE
            val long = max(info.size.width, info.size.height)
            val short = min(info.size.width, info.size.height)
            val ratio = min(1f, min(maxLong / long.toFloat(), maxShort / short.toFloat()))
            decoder.setTargetSize(
                (info.size.width * ratio).toInt().coerceAtLeast(1),
                (info.size.height * ratio).toInt().coerceAtLeast(1),
            )
        }
        if (!decoded.hasAlpha()) return decoded
        // JPEG has no transparency and would turn it black.
        return createBitmap(decoded.width, decoded.height).also {
            Canvas(it).apply {
                drawColor(Color.WHITE)
                drawBitmap(decoded, 0f, 0f, null)
            }
        }
    }

    private companion object {
        val SAFE_TYPES = setOf("image/jpeg", "image/png", "image/gif")
        val QUALITIES = listOf(90, 80, 70, 55, 40)
        const val SMALLEST = 160
    }
}

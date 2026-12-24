package com.lintumi.app.ui.components

import android.content.Context
import android.graphics.ImageDecoder
import android.net.Uri
import android.util.LruCache
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.width
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.unit.Dp
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

private val cache = object : LruCache<String, ImageBitmap>(24 * 1024 * 1024) {
    override fun sizeOf(key: String, value: ImageBitmap) = value.width * value.height * 4
}

/** Contact photos and picture messages: local files only, so a full image library is not needed. */
@Composable
fun rememberUriImage(uri: Uri, longestSide: Dp): ImageBitmap? {
    val context = LocalContext.current
    val px = with(LocalDensity.current) { longestSide.roundToPx() }
    val key = "$uri@$px"
    val image by produceState(cache.get(key), key) {
        if (value == null) value = withContext(Dispatchers.IO) { decode(context, uri, px) }?.also { cache.put(key, it) }
    }
    return image
}

private fun decode(context: Context, uri: Uri, px: Int): ImageBitmap? = try {
    ImageDecoder.decodeBitmap(ImageDecoder.createSource(context.contentResolver, uri)) { decoder, info, _ ->
        val scale = px.toFloat() / maxOf(info.size.width, info.size.height)
        if (scale < 1f) {
            decoder.setTargetSize((info.size.width * scale).toInt().coerceAtLeast(1), (info.size.height * scale).toInt().coerceAtLeast(1))
        }
    }.asImageBitmap()
} catch (_: Exception) {
    // Deleted, unreadable or not an image after all: the caller shows its placeholder.
    null
}

package com.lintumi.app.ui.format

import android.content.ClipData
import android.content.ClipDescription
import android.content.ClipboardManager
import android.content.Context
import android.os.Build
import android.os.PersistableBundle

/** [sensitive] keeps codes out of the clipboard preview and out of synced clipboards. */
fun copyText(context: Context, text: String, sensitive: Boolean) {
    val clip = ClipData.newPlainText("", text)
    if (sensitive) {
        // The constant only exists since Android 13; older keyboards already read the same key.
        val flag = if (Build.VERSION.SDK_INT >= 33) ClipDescription.EXTRA_IS_SENSITIVE else "android.content.extra.IS_SENSITIVE"
        clip.description.extras = PersistableBundle().apply { putBoolean(flag, true) }
    }
    context.getSystemService(ClipboardManager::class.java).setPrimaryClip(clip)
}

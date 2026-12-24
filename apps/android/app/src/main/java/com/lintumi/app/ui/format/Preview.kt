package com.lintumi.app.ui.format

import androidx.annotation.StringRes
import androidx.compose.runtime.Composable
import androidx.compose.ui.res.stringResource
import com.lintumi.app.R
import com.lintumi.app.core.Download
import com.lintumi.app.core.Message

/** One line for a message: its text, or what is attached when there is no text. */
@Composable
fun previewText(message: Message): String {
    val mime = message.attachments.firstOrNull()?.mime.orEmpty()
    val text = message.body.ifBlank {
        when (message.download) {
            Download.Running -> stringResource(R.string.download_running)
            // A tap in the inbox opens the conversation, so the retry is only offered there.
            Download.Failed -> stringResource(R.string.download_failed_short)
            Download.Gone -> stringResource(R.string.download_gone)
            null -> if (message.attachments.isEmpty()) "" else stringResource(attachmentLabel(mime))
        }
    }
    // Line breaks would leave the single line half empty.
    val line = text.replace('\n', ' ')
    return if (message.outgoing) stringResource(R.string.you_prefix, line) else line
}

@StringRes
fun attachmentLabel(mime: String): Int = when {
    mime.startsWith("image/") -> R.string.attachment_photo
    mime.startsWith("video/") -> R.string.attachment_video
    mime.startsWith("audio/") -> R.string.attachment_audio
    else -> R.string.attachment_file
}

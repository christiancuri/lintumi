package com.lintumi.app.ui.conversation

import android.content.Context
import android.content.Intent
import android.net.Uri
import android.provider.OpenableColumns
import android.text.format.Formatter
import android.widget.Toast
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.combinedClickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.InsertDriveFile
import androidx.compose.material.icons.outlined.Close
import androidx.compose.material.icons.outlined.GraphicEq
import androidx.compose.material.icons.outlined.Image
import androidx.compose.material.icons.outlined.PlayCircle
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import com.lintumi.app.R
import com.lintumi.app.core.Attachment
import com.lintumi.app.ui.components.RoundIconButton
import com.lintumi.app.ui.components.rememberUriImage
import com.lintumi.app.ui.format.attachmentLabel
import com.lintumi.app.ui.theme.LintumiTheme

@Composable
fun AttachmentView(attachment: Attachment, out: Boolean, onLongClick: () -> Unit) {
    val context = LocalContext.current
    val colors = LintumiTheme.colors
    val label = stringResource(attachmentLabel(attachment.mime))
    val failed = stringResource(R.string.open_failed)
    val open = { if (!context.view(attachment)) Toast.makeText(context, failed, Toast.LENGTH_SHORT).show() }
    val image = if (attachment.mime.startsWith("image/")) rememberUriImage(attachment.uri, 320.dp) else null
    val press = Modifier.combinedClickable(
        role = Role.Button, onLongClickLabel = stringResource(R.string.message_options), onLongClick = onLongClick, onClick = open,
    )
    if (image != null) {
        Image(
            image, label,
            Modifier
                .widthIn(max = 240.dp)
                .heightIn(max = 320.dp)
                .aspectRatio(image.width.toFloat() / image.height, matchHeightConstraintsFirst = image.height > image.width)
                .clip(RoundedCornerShape(20.dp))
                .then(press),
            contentScale = ContentScale.Crop,
        )
        return
    }
    val ink = if (out) colors.onBubbleOut else colors.foreground
    Row(
        Modifier
            .clip(RoundedCornerShape(20.dp))
            .background(if (out) colors.bubbleOut else colors.mist)
            .then(press)
            .padding(horizontal = 15.dp, vertical = 12.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        Icon(attachment.icon(), null, Modifier.size(22.dp), tint = ink)
        Column {
            Text(
                attachment.name.ifBlank { label }, color = ink, style = MaterialTheme.typography.titleSmall,
                maxLines = 1, overflow = TextOverflow.Ellipsis,
            )
            if (attachment.size > 0) {
                Text(Formatter.formatShortFileSize(context, attachment.size), color = ink, style = MaterialTheme.typography.labelSmall)
            }
        }
    }
}

/** A picked file above the text field, with a button that takes it out again. */
@Composable
fun PickedAttachment(attachment: Attachment, onRemove: () -> Unit) {
    val colors = LintumiTheme.colors
    val name = attachment.name.ifBlank { stringResource(attachmentLabel(attachment.mime)) }
    val image = if (attachment.mime.startsWith("image/")) rememberUriImage(attachment.uri, 160.dp) else null
    Box {
        Box(
            Modifier.padding(top = 8.dp, end = 8.dp).size(72.dp).clip(RoundedCornerShape(14.dp)).background(colors.mist),
            contentAlignment = Alignment.Center,
        ) {
            if (image != null) {
                Image(image, name, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
            } else {
                Icon(attachment.icon(), name, Modifier.size(24.dp), tint = colors.muted)
            }
        }
        RoundIconButton(
            Icons.Outlined.Close, stringResource(R.string.remove_attachment, name), onRemove,
            // Moves the small circle to the corner; the touch target around it stays 48 dp.
            Modifier.align(Alignment.TopEnd).offset(x = 12.dp, y = (-12).dp),
            size = 24.dp, iconSize = 14.dp, field = colors.foreground, ink = colors.background,
        )
    }
}

private fun Attachment.icon(): ImageVector = when {
    mime.startsWith("image/") -> Icons.Outlined.Image
    mime.startsWith("video/") -> Icons.Outlined.PlayCircle
    mime.startsWith("audio/") -> Icons.Outlined.GraphicEq
    else -> Icons.AutoMirrored.Outlined.InsertDriveFile
}

private fun Context.view(attachment: Attachment): Boolean = try {
    startActivity(
        Intent(Intent.ACTION_VIEW).setDataAndType(attachment.uri, attachment.mime).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION),
    )
    true
} catch (_: RuntimeException) {
    // No app for this type, or the provider refuses to share the file.
    false
}

/** Name, type and size of a file from the photo picker. */
fun readAttachment(context: Context, uri: Uri): Attachment {
    val resolver = context.contentResolver
    var name = ""
    var size = 0L
    resolver.query(uri, arrayOf(OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE), null, null, null)?.use { row ->
        if (row.moveToFirst()) {
            name = row.getString(0).orEmpty()
            size = if (row.isNull(1)) 0 else row.getLong(1)
        }
    }
    return Attachment(uri, resolver.getType(uri) ?: "application/octet-stream", name, size)
}

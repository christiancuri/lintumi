package com.lintumi.app.ui.conversation

import android.util.Patterns
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.combinedClickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.LinkAnnotation
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.TextLinkStyles
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextDecoration
import androidx.compose.ui.unit.dp
import com.lintumi.app.R
import com.lintumi.app.core.Download
import com.lintumi.app.core.Message
import com.lintumi.app.core.MessageStatus
import com.lintumi.app.core.SimBook
import com.lintumi.app.core.SimLine
import com.lintumi.app.ui.components.CodeButton
import com.lintumi.app.ui.components.SimGlyph
import com.lintumi.app.ui.components.SimTag
import com.lintumi.app.ui.format.Times
import com.lintumi.app.ui.format.copyText
import com.lintumi.app.ui.format.displayCode
import com.lintumi.app.ui.theme.LintumiTheme
import com.lintumi.app.ui.theme.codeStyle

@Composable
fun MessageItem(
    item: ChatRow.Item,
    book: SimBook,
    group: Boolean,
    times: Times,
    senderName: (String) -> String,
    /** With the line to use in place of the text's own. */
    onRetry: (subscriptionId: Int?) -> Unit,
    onDelete: () -> Unit,
) {
    val message = item.message
    val line = book.of(message)
    val retry = retryChoices(message, book)
    val out = message.outgoing
    val side = if (out) Alignment.End else Alignment.Start
    Box(Modifier.fillMaxWidth(), contentAlignment = if (out) Alignment.CenterEnd else Alignment.CenterStart) {
        Column(Modifier.fillMaxWidth(0.78f), verticalArrangement = Arrangement.spacedBy(6.dp), horizontalAlignment = side) {
            if (group && !out && item.first) {
                message.from?.let { Meta(senderName(it), Modifier.padding(top = 6.dp)) }
            }
            WithMenu(message, book, retry, onRetry, onDelete) { open ->
                Column(verticalArrangement = Arrangement.spacedBy(6.dp), horizontalAlignment = side) {
                    message.download?.let { DownloadBubble(it, open) { onRetry(null) } }
                    message.attachments.forEach { AttachmentView(it, out, onLongClick = open) }
                    if (message.code != null && !out) {
                        CodeBubble(message, message.code, line?.let { it to book.shortName(it) }, open)
                    } else if (message.body.isNotBlank()) {
                        TextBubble(message.body, out, open)
                    }
                }
            }
            if (item.newLine && message.status != MessageStatus.Failed) {
                line?.let { SimTag(it, book.name(it), Modifier.padding(horizontal = 6.dp), MaterialTheme.typography.labelSmall) }
            }
            if (item.last) {
                if (message.status == MessageStatus.Failed && line != null) FailedStatus(line, book, retry, onRetry)
                else Status(message, times) { onRetry(null) }
            }
        }
    }
}

@Composable
private fun Meta(text: String, modifier: Modifier = Modifier, color: Color = LintumiTheme.colors.muted, align: TextAlign? = null) {
    Text(text, modifier.padding(horizontal = 6.dp), style = MaterialTheme.typography.labelSmall, color = color, textAlign = align)
}

@Composable
private fun Status(message: Message, times: Times, onRetry: () -> Unit) {
    val clock = times.clock(message.at)
    val status = when (message.status) {
        MessageStatus.Received -> return Meta(clock)
        MessageStatus.Failed -> return Box(
            Modifier.clip(CircleShape).clickable(role = Role.Button, onClick = onRetry).heightIn(min = 48.dp),
            contentAlignment = Alignment.Center,
        ) { Meta(stringResource(R.string.status_failed), color = LintumiTheme.colors.danger) }
        MessageStatus.Pending -> return Meta(stringResource(R.string.status_sending))
        MessageStatus.Sent -> R.string.status_sent
        MessageStatus.Delivered -> R.string.status_delivered
    }
    Meta(stringResource(R.string.sender_and_time, stringResource(status), clock))
}

/** What a failed text can do next. */
internal data class RetryChoices(
    /** Its own line is still there, or not known, as before lines had names. */
    val again: Boolean,
    val others: List<SimLine>,
)

internal fun retryChoices(message: Message, book: SimBook): RetryChoices {
    val line = book.of(message)
    if (line == null || message.status != MessageStatus.Failed) return RetryChoices(true, emptyList())
    return RetryChoices(line.slot != null, book.inPhone.filter { it.subscriptionId != line.subscriptionId })
}

/** With two lines, a failed text says which one it used and offers the other. */
@Composable
private fun FailedStatus(line: SimLine, book: SimBook, retry: RetryChoices, onRetry: (subscriptionId: Int?) -> Unit) {
    val text = if (line.slot == null) R.string.sim_gone else R.string.sim_failed
    Column(horizontalAlignment = Alignment.End) {
        Meta(stringResource(text, book.name(line)), color = LintumiTheme.colors.danger, align = TextAlign.End)
        FlowRow(horizontalArrangement = Arrangement.End) {
            if (retry.again) RetryButton(stringResource(R.string.try_again)) { onRetry(null) }
            retry.others.forEach { other ->
                RetryButton(stringResource(R.string.sim_send_with, book.name(other)), other) { onRetry(other.subscriptionId) }
            }
        }
    }
}

@Composable
private fun RetryButton(text: String, line: SimLine? = null, onClick: () -> Unit) {
    Row(
        Modifier.clip(CircleShape).clickable(role = Role.Button, onClick = onClick).heightIn(min = 48.dp).padding(horizontal = 8.dp),
        horizontalArrangement = Arrangement.spacedBy(4.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        line?.let { SimGlyph(it) }
        Text(text, style = MaterialTheme.typography.labelMedium)
    }
}

private fun bubbleShape(out: Boolean) =
    RoundedCornerShape(topStart = 20.dp, topEnd = 20.dp, bottomEnd = if (out) 6.dp else 20.dp, bottomStart = if (out) 20.dp else 6.dp)

@Composable
private fun TextBubble(body: String, out: Boolean, onLongClick: () -> Unit) {
    val colors = LintumiTheme.colors
    val ink = if (out) colors.onBubbleOut else colors.foreground
    Box(
        Modifier
            .clip(bubbleShape(out))
            .background(if (out) colors.bubbleOut else colors.mist)
            .longClickable(onLongClick)
            .padding(horizontal = 15.dp, vertical = 10.dp),
    ) {
        Text(rememberLinks(body, ink), color = ink, style = MaterialTheme.typography.bodyMedium)
    }
}

/** Stands in for an MMS whose content is not on the phone. Only a failed one can be tapped. */
@Composable
private fun DownloadBubble(download: Download, onLongClick: () -> Unit, onRetry: () -> Unit) {
    val colors = LintumiTheme.colors
    val failed = download == Download.Failed
    val press = if (failed) {
        Modifier.combinedClickable(
            role = Role.Button, onLongClickLabel = stringResource(R.string.message_options), onLongClick = onLongClick, onClick = onRetry,
        )
    } else {
        Modifier.longClickable(onLongClick)
    }
    Row(
        Modifier
            .clip(bubbleShape(out = false))
            .background(colors.mist)
            .then(press)
            .heightIn(min = if (failed) 48.dp else 0.dp)
            .padding(horizontal = 15.dp, vertical = 10.dp),
        horizontalArrangement = Arrangement.spacedBy(10.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        if (download == Download.Running) {
            CircularProgressIndicator(Modifier.size(16.dp), color = colors.primary, strokeWidth = 2.dp)
        }
        Text(
            stringResource(
                when (download) {
                    Download.Running -> R.string.download_running
                    Download.Failed -> R.string.download_failed
                    Download.Gone -> R.string.download_gone
                },
            ),
            color = if (failed) colors.danger else colors.muted, style = MaterialTheme.typography.bodyMedium,
        )
    }
}

@Composable
private fun CodeBubble(message: Message, code: String, line: Pair<SimLine, String>?, onLongClick: () -> Unit) {
    val colors = LintumiTheme.colors
    Column(
        Modifier
            .widthIn(max = 300.dp)
            .clip(bubbleShape(out = false))
            .background(colors.mist)
            .longClickable(onLongClick),
    ) {
        Text(
            rememberLinks(message.body, colors.foreground), Modifier.padding(horizontal = 16.dp, vertical = 12.dp),
            style = MaterialTheme.typography.bodyMedium,
        )
        Row(
            Modifier
                .padding(start = 8.dp, end = 8.dp, bottom = 8.dp)
                .fillMaxWidth()
                .clip(RoundedCornerShape(14.dp))
                .background(colors.codeField)
                .padding(start = 14.dp, end = 10.dp, top = 8.dp, bottom = 8.dp),
            horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                Text(displayCode(code), style = codeStyle(22), maxLines = 1)
                line?.let { (sim, name) -> SimTag(sim, stringResource(R.string.sim_to, name), color = colors.foreground) }
            }
            CodeButton(code)
        }
    }
}

@Composable
private fun Modifier.longClickable(onLongClick: () -> Unit) = combinedClickable(
    interactionSource = null, indication = null,
    onLongClickLabel = stringResource(R.string.message_options), onLongClick = onLongClick, onClick = {},
)

@Composable
private fun WithMenu(
    message: Message, book: SimBook, retry: RetryChoices, onRetry: (subscriptionId: Int?) -> Unit, onDelete: () -> Unit,
    content: @Composable (open: () -> Unit) -> Unit,
) {
    val context = LocalContext.current
    val colors = LintumiTheme.colors
    var menu by remember { mutableStateOf(false) }
    Box {
        content { menu = true }
        DropdownMenu(menu, { menu = false }, containerColor = colors.raised) {
            if (retry.again && (message.status == MessageStatus.Failed || message.download == Download.Failed)) {
                DropdownMenuItem({ Text(stringResource(R.string.try_again)) }, { menu = false; onRetry(null) })
            }
            retry.others.forEach { other ->
                DropdownMenuItem(
                    { Text(stringResource(R.string.sim_send_with, book.name(other))) }, { menu = false; onRetry(other.subscriptionId) },
                    leadingIcon = { SimGlyph(other, size = 20.dp) },
                )
            }
            if (message.body.isNotBlank()) {
                DropdownMenuItem(
                    { Text(stringResource(R.string.copy_text)) },
                    { menu = false; copyText(context, message.body, sensitive = message.code != null) },
                )
            }
            DropdownMenuItem({ Text(stringResource(R.string.delete_message), color = colors.danger) }, { menu = false; onDelete() })
        }
    }
}

@Composable
private fun rememberLinks(body: String, ink: Color): AnnotatedString = remember(body, ink) { withLinks(body, ink) }

private fun withLinks(body: String, ink: Color): AnnotatedString = buildAnnotatedString {
    append(body)
    val styles = TextLinkStyles(SpanStyle(color = ink, textDecoration = TextDecoration.Underline))
    val found = Patterns.WEB_URL.matcher(body)
    while (found.find()) {
        val address = found.group()
        // The pattern also takes the end of an email address for a site.
        if (found.start() > 0 && body[found.start() - 1] == '@') continue
        val url = if (address.startsWith("http://", true) || address.startsWith("https://", true)) address else "https://$address"
        addLink(LinkAnnotation.Url(url, styles), found.start(), found.end())
    }
}

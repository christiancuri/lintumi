package com.lintumi.app.ui.inbox

import androidx.compose.foundation.background
import androidx.compose.foundation.combinedClickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.shape.CircleShape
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
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.CustomAccessibilityAction
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.customActions
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import com.lintumi.app.R
import com.lintumi.app.core.Conversation
import com.lintumi.app.core.Message
import com.lintumi.app.core.MessageStatus
import com.lintumi.app.ui.components.Avatar
import com.lintumi.app.ui.components.CodeButton
import com.lintumi.app.ui.components.SimGlyph
import com.lintumi.app.ui.components.simBook
import com.lintumi.app.ui.format.Times
import com.lintumi.app.ui.format.previewText
import com.lintumi.app.ui.theme.LintumiTheme
import com.lintumi.app.ui.theme.meta

@Composable
fun ConversationRow(
    conversation: Conversation,
    now: Long,
    times: Times,
    draft: String?,
    showCopy: Boolean,
    onOpen: () -> Unit,
    onMarkRead: () -> Unit,
    onDelete: () -> Unit,
    modifier: Modifier = Modifier,
    /** Search results show the message that was found in place of the last one. */
    message: Message = conversation.last,
) {
    val colors = LintumiTheme.colors
    val type = MaterialTheme.typography
    val unread = conversation.unread > 0
    var menu by remember { mutableStateOf(false) }
    val markRead = stringResource(R.string.mark_read)
    val delete = stringResource(R.string.delete_conversation)
    Box(modifier) {
        Row(
            Modifier
                .fillMaxWidth()
                .combinedClickable(
                    onLongClickLabel = stringResource(R.string.conversation_options),
                    onLongClick = { menu = true },
                    onClick = onOpen,
                )
                .semantics {
                    customActions = listOf(CustomAccessibilityAction(delete) { onDelete(); true })
                }
                .padding(start = 16.dp, end = 20.dp, top = 12.dp, bottom = 12.dp),
            horizontalArrangement = Arrangement.spacedBy(14.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            ConversationAvatar(conversation, now)
            Column(Modifier.weight(1f)) {
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    Text(
                        conversation.title, Modifier.weight(1f).alignByBaseline(), maxLines = 1, overflow = TextOverflow.Ellipsis,
                        style = type.bodyLarge, fontWeight = if (unread) FontWeight.SemiBold else FontWeight.Medium,
                    )
                    Text(
                        times.inbox(message.at, now), Modifier.alignByBaseline(),
                        style = type.meta, color = if (unread) colors.primary else colors.muted,
                    )
                }
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
                    val failed = draft == null && message.status == MessageStatus.Failed
                    Text(
                        when {
                            draft != null -> stringResource(R.string.draft_prefix, draft.replace('\n', ' '))
                            failed -> stringResource(R.string.status_not_sent)
                            else -> previewText(message)
                        },
                        Modifier.weight(1f), maxLines = 1, overflow = TextOverflow.Ellipsis, style = type.bodySmall,
                        color = when {
                            failed -> colors.danger
                            unread -> colors.foreground
                            else -> colors.muted
                        },
                    )
                    val book = simBook()
                    book.of(message)?.let { SimGlyph(it, book.name(it)) }
                    if (unread) UnreadBadge(conversation.unread)
                }
            }
            if (showCopy) conversation.last.code?.let { CodeButton(it) }
        }
        DropdownMenu(menu, { menu = false }, containerColor = colors.raised) {
            if (unread) DropdownMenuItem({ Text(markRead) }, { menu = false; onMarkRead() })
            DropdownMenuItem({ Text(delete, color = colors.danger) }, { menu = false; onDelete() })
        }
    }
}

@Composable
fun ConversationAvatar(conversation: Conversation, now: Long, size: Dp = 48.dp) {
    val last = conversation.last
    Avatar(
        conversation.title, size = size, photo = conversation.photo, person = conversation.canReply,
        group = conversation.addresses.size > 1, codeSender = last.code != null,
        freshCode = last.hasFreshCode(now) || (last.code != null && conversation.unread > 0),
    )
}

@Composable
private fun UnreadBadge(count: Int) {
    val colors = LintumiTheme.colors
    val label = pluralStringResource(R.plurals.unread_count, count, count)
    Box(
        Modifier
            .heightIn(min = 20.dp)
            .widthIn(min = 20.dp)
            .clip(CircleShape)
            .background(colors.primary)
            .padding(horizontal = 5.dp)
            .clearAndSetSemantics { contentDescription = label },
        contentAlignment = Alignment.Center,
    ) {
        Text(
            if (count > 99) "99+" else count.toString(),
            style = MaterialTheme.typography.labelSmall, fontWeight = FontWeight.SemiBold, color = colors.onPrimary,
        )
    }
}

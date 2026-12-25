package com.lintumi.app.ui.conversation

import android.content.Context
import android.content.Intent
import android.net.Uri
import android.provider.ContactsContract
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowBackIos
import androidx.compose.material.icons.outlined.Call
import androidx.compose.material.icons.outlined.MoreVert
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.contentType
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.repeatOnLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import androidx.lifecycle.viewmodel.initializer
import androidx.lifecycle.viewmodel.viewModelFactory
import com.lintumi.app.R
import com.lintumi.app.core.Conversation
import com.lintumi.app.core.Message
import com.lintumi.app.core.SimBook
import com.lintumi.app.core.SimLine
import com.lintumi.app.ui.LocalDrafts
import com.lintumi.app.ui.LocalServices
import com.lintumi.app.ui.ThreadRoute
import com.lintumi.app.ui.components.Avatar
import com.lintumi.app.ui.components.ConfirmDialog
import com.lintumi.app.ui.components.RoundIconButton
import com.lintumi.app.ui.components.SimTag
import com.lintumi.app.ui.components.initialsOf
import com.lintumi.app.ui.components.simBook
import com.lintumi.app.ui.format.copyText
import com.lintumi.app.ui.format.formatAddress
import com.lintumi.app.ui.format.isPhoneNumber
import com.lintumi.app.ui.format.isShortCode
import com.lintumi.app.ui.format.rememberNow
import com.lintumi.app.ui.format.rememberTimes
import com.lintumi.app.ui.inbox.ConversationAvatar
import com.lintumi.app.ui.runCatchingApp
import com.lintumi.app.ui.setup.open
import com.lintumi.app.ui.setup.read
import com.lintumi.app.ui.theme.LintumiTheme
import com.lintumi.app.ui.theme.meta
import java.time.ZoneId

@Composable
internal fun ConversationScreen(route: ThreadRoute, onBack: () -> Unit) {
    val services = LocalServices.current
    val drafts = LocalDrafts.current
    val context = LocalContext.current
    val model = viewModel<ConversationViewModel>(
        factory = viewModelFactory {
            initializer { ConversationViewModel(services, drafts, route.threadId, route.addresses, route.body) }
        },
    )
    val conversation by model.conversation.collectAsStateWithLifecycle()
    val messages by model.messages.collectAsStateWithLifecycle()
    var deletingThread by remember { mutableStateOf(false) }
    var deleting by remember { mutableStateOf<Message?>(null) }

    val addresses = conversation?.addresses ?: route.addresses.ifEmpty { messages?.firstOrNull()?.addresses.orEmpty() }
    val title = conversation?.title
        ?: model.contactName
        ?: addresses.joinToString(", ") { formatAddress(context, it) }

    // Texts that arrive while the conversation is on screen are read at once.
    // Keyed by message, since the next one can come before the last is marked.
    val unread = messages?.findLast { !it.outgoing && !it.read }?.key
    val owner = LocalLifecycleOwner.current
    LaunchedEffect(unread, owner) {
        if (unread != null) owner.lifecycle.repeatOnLifecycle(Lifecycle.State.RESUMED) { model.markRead() }
    }

    val book = simBook()
    val lastSim = messages?.filter { it.subscriptionId != null }?.maxByOrNull { it.at }?.subscriptionId
    Column(Modifier.fillMaxSize().statusBarsPadding().imePadding()) {
        Header(conversation, title, addresses, if (book.all.size < 2) null else book.find(lastSim), book, onBack, onDelete = { deletingThread = true })
        HorizontalDivider(color = LintumiTheme.colors.border)
        MessageList(
            messages.orEmpty(), book, addresses.size > 1, route.focus, Modifier.weight(1f),
            onRetry = model::retry, onDelete = { deleting = it },
        )
        when {
            conversation?.canReply == false -> NoReplies()
            addresses.size > 1 -> Composer(model, lastSim, stringResource(R.string.text_group))
            // The composer needs somebody to write to; until the first load there is nobody.
            addresses.isNotEmpty() -> {
                val name = if (initialsOf(title) == null) title else title.substringBefore(' ')
                Composer(model, lastSim, stringResource(R.string.text_person, name))
            }
        }
    }

    if (deletingThread) {
        ConfirmDialog(
            stringResource(R.string.delete_conversation_title), stringResource(R.string.delete_conversation_text),
            stringResource(R.string.delete), danger = true, onDismiss = { deletingThread = false },
            onConfirm = {
                deletingThread = false
                model.deleteThread(onBack)
            },
        )
    }
    deleting?.let { message ->
        ConfirmDialog(
            stringResource(R.string.delete_message_title), stringResource(R.string.delete_message_text),
            stringResource(R.string.delete), danger = true, onDismiss = { deleting = null },
            onConfirm = {
                deleting = null
                model.delete(message)
            },
        )
    }
}

@Composable
private fun Header(
    conversation: Conversation?, title: String, addresses: List<String>, line: SimLine?, book: SimBook, onBack: () -> Unit, onDelete: () -> Unit,
) {
    val context = LocalContext.current
    val colors = LintumiTheme.colors
    val address = addresses.singleOrNull()
    val canCall = address != null && (conversation?.canCall ?: isPhoneNumber(address))
    var menu by remember { mutableStateOf(false) }
    Row(
        Modifier.padding(start = 6.dp, end = 6.dp, top = 2.dp, bottom = 10.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        RoundIconButton(Icons.AutoMirrored.Outlined.ArrowBackIos, stringResource(R.string.back), onBack, iconSize = 20.dp)
        Box(Modifier.padding(start = 6.dp, end = 10.dp)) {
            if (conversation != null) {
                ConversationAvatar(conversation, rememberNow(), size = 42.dp)
            } else {
                Avatar(title, size = 42.dp, group = addresses.size > 1)
            }
        }
        Column(Modifier.weight(1f)) {
            Text(
                title, Modifier.semantics { heading() }, style = MaterialTheme.typography.titleLarge,
                maxLines = 1, overflow = TextOverflow.Ellipsis,
            )
            val detail = when {
                addresses.size > 1 -> pluralStringResource(R.plurals.people_count, addresses.size, addresses.size)
                address == null -> null
                isShortCode(address) -> stringResource(R.string.short_code, address)
                else -> formatAddress(context, address).takeIf { it != title }
            }
            detail?.let { Text(it, style = MaterialTheme.typography.meta, color = colors.muted, maxLines = 1) }
            // The newest text's line. The list below only says when it changes.
            line?.let { SimTag(it, book.name(it)) }
        }
        if (canCall) {
            RoundIconButton(
                Icons.Outlined.Call, stringResource(R.string.call),
                { context.open(Intent(Intent.ACTION_DIAL, Uri.fromParts("tel", address, null))) },
            )
        }
        Box {
            RoundIconButton(Icons.Outlined.MoreVert, stringResource(R.string.more), { menu = true })
            DropdownMenu(menu, { menu = false }, containerColor = colors.raised) {
                if (address != null) {
                    DropdownMenuItem(
                        { Text(stringResource(R.string.copy_number)) },
                        { menu = false; copyText(context, address, sensitive = false) },
                    )
                    // Without a contact, the title is the number itself.
                    if (canCall && initialsOf(title) == null) {
                        DropdownMenuItem({ Text(stringResource(R.string.add_contact)) }, { menu = false; context.addContact(address) })
                    }
                }
                DropdownMenuItem(
                    { Text(stringResource(R.string.delete_conversation), color = colors.danger) },
                    { menu = false; onDelete() },
                )
            }
        }
    }
}

private fun Context.addContact(address: String) = open(
    Intent(Intent.ACTION_INSERT_OR_EDIT)
        .setType(ContactsContract.Contacts.CONTENT_ITEM_TYPE)
        .putExtra(ContactsContract.Intents.Insert.PHONE, address),
)

@Composable
private fun MessageList(
    messages: List<Message>, book: SimBook, group: Boolean, focus: String, modifier: Modifier,
    onRetry: (Message, subscriptionId: Int?) -> Unit, onDelete: (Message) -> Unit,
) {
    val context = LocalContext.current
    val times = rememberTimes()
    val now = rememberNow()
    val names = rememberSenderNames(messages, group)
    val rows = remember(messages) { chatRows(messages, ZoneId.systemDefault()) }
    val list = rememberLazyListState()
    val newest = (rows.firstOrNull() as? ChatRow.Item)?.message
    var focused by rememberSaveable { mutableStateOf(focus.isEmpty()) }
    LaunchedEffect(newest?.key) {
        if (newest == null) return@LaunchedEffect
        if (!focused) {
            focused = true
            val index = rows.indexOfFirst { it.key == focus }
            if (index >= 0) return@LaunchedEffect list.scrollToItem(index)
        }
        // Someone reading older messages is left where they are.
        if (newest.outgoing || list.firstVisibleItemIndex <= 2) list.scrollToItem(0)
    }
    LazyColumn(
        modifier.fillMaxWidth(), list, reverseLayout = true, contentPadding = PaddingValues(horizontal = 16.dp, vertical = 12.dp),
        verticalArrangement = Arrangement.spacedBy(6.dp, Alignment.Bottom),
    ) {
        items(rows, key = { it.key }, contentType = { it is ChatRow.Day }) { row ->
            when (row) {
                is ChatRow.Day -> Text(
                    times.day(row.at, now), Modifier.fillMaxWidth().padding(vertical = 8.dp), textAlign = TextAlign.Center,
                    style = MaterialTheme.typography.meta, color = LintumiTheme.colors.muted,
                )
                is ChatRow.Item -> MessageItem(
                    row, book, group, times, senderName = { names[it] ?: formatAddress(context, it) },
                    onRetry = { onRetry(row.message, it) }, onDelete = { onDelete(row.message) },
                )
            }
        }
    }
}

/** Names for the people writing in a group; the conversation only carries them joined together. */
@Composable
private fun rememberSenderNames(messages: List<Message>, group: Boolean): Map<String, String> {
    val repository = LocalServices.current.messages
    val senders = remember(messages, group) { if (group) messages.mapNotNull { it.from }.toSet() else emptySet() }
    val names by produceState(emptyMap<String, String>(), senders) {
        runCatchingApp {
            value = senders.mapNotNull { address -> repository.contacts(address).firstOrNull()?.let { address to it.name } }.toMap()
        }
    }
    return names
}

@Composable
private fun NoReplies() {
    val colors = LintumiTheme.colors
    val shape = RoundedCornerShape(18.dp)
    Text(
        stringResource(R.string.no_replies),
        Modifier
            .navigationBarsPadding()
            .padding(start = 16.dp, end = 16.dp, top = 4.dp, bottom = 16.dp)
            .fillMaxWidth()
            .border(1.dp, colors.border, shape)
            .padding(horizontal = 18.dp, vertical = 14.dp),
        style = MaterialTheme.typography.bodySmall, color = colors.muted,
    )
}

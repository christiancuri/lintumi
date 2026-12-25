package com.lintumi.app.ui.inbox

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Close
import androidx.compose.material.icons.outlined.Edit
import androidx.compose.material.icons.outlined.LaptopMac
import androidx.compose.material.icons.outlined.Search
import androidx.compose.material.icons.outlined.Tune
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.minimumInteractiveComponentSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.shadow
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalSoftwareKeyboardController
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.LifecycleResumeEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.lintumi.app.R
import com.lintumi.app.core.Conversation
import com.lintumi.app.core.Message
import com.lintumi.app.ui.LocalDrafts
import com.lintumi.app.ui.LocalPhoneSetup
import com.lintumi.app.ui.LocalServices
import com.lintumi.app.ui.components.CodeButton
import com.lintumi.app.ui.components.ConfirmDialog
import com.lintumi.app.ui.components.RoundIconButton
import com.lintumi.app.ui.components.ScreenTitle
import com.lintumi.app.ui.components.SimTag
import com.lintumi.app.ui.components.simBook
import com.lintumi.app.ui.format.Times
import com.lintumi.app.ui.format.displayCode
import com.lintumi.app.ui.format.rememberNow
import com.lintumi.app.ui.format.rememberTimes
import com.lintumi.app.ui.runCatchingApp
import com.lintumi.app.ui.setup.rememberSmsRoleRequest
import com.lintumi.app.ui.theme.LintumiTheme
import com.lintumi.app.ui.theme.codeStyle
import com.lintumi.app.ui.theme.meta
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

@Composable
fun InboxScreen(
    onOpen: (threadId: Long, focus: String) -> Unit,
    onNew: () -> Unit,
    onDevices: () -> Unit,
    onSettings: () -> Unit,
) {
    val messages = LocalServices.current.messages
    val context = LocalContext.current
    val phone = LocalPhoneSetup.current
    var isDefault by remember { mutableStateOf(phone.isDefaultSms(context)) }
    LifecycleResumeEffect(phone) {
        isDefault = phone.isDefaultSms(context)
        onPauseOrDispose {}
    }
    if (!isDefault) {
        Column(Modifier.fillMaxSize().statusBarsPadding()) {
            TopRow(onDevices, onSettings)
            NotDefaultCard { isDefault = phone.isDefaultSms(context) }
        }
        return
    }

    val scope = rememberCoroutineScope()
    val conversations by messages.conversations.collectAsStateWithLifecycle()
    val drafts by LocalDrafts.current.drafts.collectAsStateWithLifecycle()
    val now = rememberNow()
    val times = rememberTimes()
    var filter by rememberSaveable { mutableStateOf(InboxFilter.All) }
    var query by rememberSaveable { mutableStateOf("") }
    var deleting by remember { mutableStateOf<Conversation?>(null) }
    val searching = query.isNotBlank()
    val hits by produceState(emptyList<Message>(), query) {
        if (query.isBlank()) {
            value = emptyList()
            return@produceState
        }
        delay(200)
        runCatchingApp { value = messages.search(query.trim()) }
    }
    BackHandler(enabled = searching) { query = "" }

    Box(Modifier.fillMaxSize().statusBarsPadding().imePadding()) {
        Column(Modifier.fillMaxSize()) {
            TopRow(onDevices, onSettings)
            SearchField(query, { query = it }, Modifier.padding(start = 16.dp, end = 16.dp, top = 8.dp))
            val list = conversations
            if (!searching) {
                Filters(filter) { filter = it }
                list?.firstOrNull { it.last.hasFreshCode(now) }?.let { FreshCodeCard(it, now, times) }
            }
            val row: @Composable (Conversation, Message, String) -> Unit = { conversation, message, focus ->
                ConversationRow(
                    conversation, now, times, message = message,
                    draft = drafts[conversation.threadId].takeIf { !searching },
                    showCopy = !searching && filter == InboxFilter.Codes,
                    onOpen = { onOpen(conversation.threadId, focus) },
                    onMarkRead = { scope.launch { runCatchingApp { messages.markRead(conversation.threadId) } } },
                    onDelete = { deleting = conversation },
                )
            }
            when {
                list == null -> Unit
                searching -> SearchResults(query, list, hits, row)
                else -> {
                    val shown = list.filtered(filter)
                    if (shown.isEmpty()) {
                        EmptyText(stringResource(if (list.isEmpty()) R.string.inbox_empty else R.string.filter_empty))
                    } else {
                        LazyColumn(contentPadding = BottomSpace) {
                            items(shown, key = { it.threadId }) { row(it, it.last, "") }
                        }
                    }
                }
            }
        }
        if (!searching) NewTextButton(onNew, Modifier.align(Alignment.BottomEnd))
    }

    deleting?.let { conversation ->
        ConfirmDialog(
            stringResource(R.string.delete_conversation_title), stringResource(R.string.delete_conversation_text),
            stringResource(R.string.delete), danger = true, onDismiss = { deleting = null },
            onConfirm = {
                deleting = null
                scope.launch { runCatchingApp { messages.deleteThread(conversation.threadId) } }
            },
        )
    }
}

/** Keeps the last row clear of the button and the navigation bar. */
private val BottomSpace = PaddingValues(bottom = 132.dp)

@Composable
private fun TopRow(onDevices: () -> Unit, onSettings: () -> Unit) {
    val colors = LintumiTheme.colors
    Row(
        Modifier.padding(start = 20.dp, end = 10.dp, top = 4.dp, bottom = 6.dp),
        horizontalArrangement = Arrangement.spacedBy(4.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        ScreenTitle(stringResource(R.string.inbox_title), Modifier.weight(1f))
        RoundIconButton(
            Icons.Outlined.LaptopMac, stringResource(R.string.linked_devices), onDevices, field = colors.soft, ink = colors.primary,
        )
        RoundIconButton(Icons.Outlined.Tune, stringResource(R.string.settings), onSettings)
    }
}

@Composable
private fun SearchField(query: String, onChange: (String) -> Unit, modifier: Modifier = Modifier) {
    val colors = LintumiTheme.colors
    val style = MaterialTheme.typography.bodyMedium
    val keyboard = LocalSoftwareKeyboardController.current
    BasicTextField(
        query, onChange, modifier.fillMaxWidth(), singleLine = true,
        textStyle = style.copy(color = colors.foreground), cursorBrush = SolidColor(colors.primary),
        keyboardOptions = KeyboardOptions(imeAction = ImeAction.Search),
        keyboardActions = KeyboardActions(onSearch = { keyboard?.hide() }),
        decorationBox = { field ->
            Row(
                Modifier.heightIn(min = 48.dp).clip(CircleShape).background(colors.mist).padding(start = 18.dp, end = 4.dp),
                horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically,
            ) {
                Icon(Icons.Outlined.Search, null, Modifier.size(20.dp), tint = colors.muted)
                Box(Modifier.weight(1f)) {
                    if (query.isEmpty()) Text(stringResource(R.string.search_hint), color = colors.muted, style = style, maxLines = 1)
                    field()
                }
                if (query.isNotEmpty()) {
                    RoundIconButton(
                        Icons.Outlined.Close, stringResource(R.string.search_clear), { onChange("") }, iconSize = 18.dp, ink = colors.muted,
                    )
                }
            }
        },
    )
}

@Composable
private fun Filters(current: InboxFilter, onPick: (InboxFilter) -> Unit) {
    val colors = LintumiTheme.colors
    Row(
        Modifier.horizontalScroll(rememberScrollState()).selectableGroup().padding(start = 14.dp, end = 14.dp, top = 6.dp, bottom = 2.dp),
        horizontalArrangement = Arrangement.spacedBy(4.dp),
    ) {
        InboxFilter.entries.forEach { filter ->
            val on = filter == current
            Box(
                Modifier
                    .minimumInteractiveComponentSize()
                    .heightIn(min = 44.dp)
                    .clip(CircleShape)
                    .background(if (on) colors.foreground else Color.Transparent)
                    .selectable(on, role = Role.Tab) { onPick(filter) }
                    .padding(horizontal = 16.dp),
                contentAlignment = Alignment.Center,
            ) {
                Text(
                    stringResource(
                        when (filter) {
                            InboxFilter.All -> R.string.filter_all
                            InboxFilter.Unread -> R.string.filter_unread
                            InboxFilter.People -> R.string.filter_people
                            InboxFilter.Codes -> R.string.filter_codes
                        },
                    ),
                    style = MaterialTheme.typography.labelMedium, color = if (on) colors.background else colors.muted, maxLines = 1,
                )
            }
        }
    }
}

@Composable
private fun FreshCodeCard(conversation: Conversation, now: Long, times: Times) {
    val colors = LintumiTheme.colors
    val code = conversation.last.code ?: return
    Row(
        Modifier
            .padding(start = 16.dp, end = 16.dp, top = 4.dp, bottom = 8.dp)
            .fillMaxWidth()
            .clip(RoundedCornerShape(20.dp))
            .background(colors.codeField)
            .padding(start = 18.dp, end = 14.dp, top = 14.dp, bottom = 14.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text(
                stringResource(R.string.sender_and_time, conversation.title, times.ago(conversation.last.at, now)),
                style = MaterialTheme.typography.meta, color = colors.codeLabel, maxLines = 1, overflow = TextOverflow.Ellipsis,
            )
            val book = simBook()
            book.of(conversation.last)?.let { SimTag(it, stringResource(R.string.sim_to, book.shortName(it)), color = colors.codeLabel) }
            Text(displayCode(code), style = codeStyle(28), maxLines = 1)
        }
        CodeButton(code, height = 48.dp)
    }
}

/** Stands in for the texts when another app took the SMS role: they stop arriving here, and lintumi stops reading them. */
@Composable
private fun NotDefaultCard(onResult: () -> Unit) {
    val colors = LintumiTheme.colors
    val request = rememberSmsRoleRequest(onResult)
    Column(
        Modifier
            .padding(start = 16.dp, end = 16.dp, top = 4.dp, bottom = 8.dp)
            .fillMaxWidth()
            .clip(RoundedCornerShape(20.dp))
            .background(colors.mist)
            .padding(start = 18.dp, end = 18.dp, top = 14.dp, bottom = 6.dp),
    ) {
        Text(stringResource(R.string.not_default_title), style = MaterialTheme.typography.titleMedium)
        Text(stringResource(R.string.not_default_text), style = MaterialTheme.typography.bodySmall, color = colors.muted)
        TextButton(request, contentPadding = PaddingValues(0.dp), modifier = Modifier.heightIn(min = 48.dp)) {
            Text(stringResource(R.string.setup_action_sms), style = MaterialTheme.typography.labelLarge, color = colors.primary)
        }
    }
}

@Composable
private fun SearchResults(
    query: String, conversations: List<Conversation>, hits: List<Message>, row: @Composable (Conversation, Message, String) -> Unit,
) {
    val people = remember(conversations, query) { conversations.filter { it.matches(query) } }
    val byThread = remember(conversations) { conversations.associateBy { it.threadId } }
    val texts = hits.filter { it.threadId in byThread }
    if (people.isEmpty() && texts.isEmpty()) {
        EmptyText(stringResource(R.string.search_empty, query.trim()))
        return
    }
    LazyColumn(Modifier.padding(top = 8.dp), contentPadding = BottomSpace) {
        if (people.isNotEmpty()) {
            item(key = "people") { SectionTitle(R.string.search_people) }
            items(people, key = { it.threadId }) { row(it, it.last, "") }
        }
        if (texts.isNotEmpty()) {
            item(key = "texts") { SectionTitle(R.string.search_texts) }
            items(texts, key = { it.key }) { row(byThread.getValue(it.threadId), it, it.key) }
        }
    }
}

@Composable
private fun SectionTitle(text: Int) {
    Text(
        stringResource(text), Modifier.padding(start = 20.dp, end = 20.dp, top = 12.dp, bottom = 4.dp).semantics { heading() },
        style = MaterialTheme.typography.titleSmall, color = LintumiTheme.colors.muted,
    )
}

@Composable
private fun EmptyText(text: String) {
    Box(Modifier.fillMaxSize().padding(start = 32.dp, end = 32.dp, bottom = 96.dp), contentAlignment = Alignment.Center) {
        Text(text, style = MaterialTheme.typography.bodyMedium, color = LintumiTheme.colors.muted, textAlign = TextAlign.Center)
    }
}

@Composable
private fun NewTextButton(onClick: () -> Unit, modifier: Modifier = Modifier) {
    val colors = LintumiTheme.colors
    val shape = RoundedCornerShape(20.dp)
    Row(
        modifier
            .navigationBarsPadding()
            .padding(end = 20.dp, bottom = 16.dp)
            .shadow(8.dp, shape)
            .clip(shape)
            .background(colors.primary)
            .clickable(role = Role.Button, onClick = onClick)
            .heightIn(min = 56.dp)
            .padding(start = 20.dp, end = 24.dp),
        horizontalArrangement = Arrangement.spacedBy(10.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        Icon(Icons.Outlined.Edit, null, Modifier.size(20.dp), tint = colors.onPrimary)
        Text(stringResource(R.string.new_text), style = MaterialTheme.typography.titleMedium, color = colors.onPrimary)
    }
}

package com.lintumi.app.ui.compose

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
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
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Close
import androidx.compose.material.icons.outlined.GroupAdd
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.minimumInteractiveComponentSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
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
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import com.lintumi.app.R
import com.lintumi.app.core.ContactHit
import com.lintumi.app.ui.LocalServices
import com.lintumi.app.ui.components.Avatar
import com.lintumi.app.ui.components.BackBar
import com.lintumi.app.ui.components.DangerText
import com.lintumi.app.ui.components.PrimaryButton
import com.lintumi.app.ui.components.RoundIconButton
import com.lintumi.app.ui.components.ScreenTitle
import com.lintumi.app.ui.format.formatAddress
import com.lintumi.app.ui.format.isPhoneNumber
import com.lintumi.app.ui.runCatchingApp
import com.lintumi.app.ui.theme.LintumiTheme
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

@Composable
fun NewTextScreen(onBack: () -> Unit, onOpen: (threadId: Long, addresses: List<String>) -> Unit) {
    val messages = LocalServices.current.messages
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    val colors = LintumiTheme.colors
    var query by rememberSaveable { mutableStateOf("") }
    var picked by remember { mutableStateOf(emptyList<ContactHit>()) }
    var error by remember { mutableStateOf<Int?>(null) }
    val contacts by produceState(null as List<ContactHit>?, query) {
        if (query.isNotEmpty()) delay(150)
        runCatchingApp { value = messages.contacts(query.trim()) } ?: return@produceState
        value = emptyList()
    }
    val typed = query.trim().takeIf { isPhoneNumber(it) }

    fun open(addresses: List<String>) {
        scope.launch { error = runCatchingApp { onOpen(messages.threadFor(addresses), addresses) } }
    }
    fun add(hit: ContactHit) {
        if (picked.none { it.address == hit.address }) picked = picked + hit
        query = ""
    }
    /** One tap opens the conversation; once a group is started, a tap adds to it. */
    fun choose(hit: ContactHit) = if (picked.isEmpty()) open(listOf(hit.address)) else add(hit)

    Column(Modifier.fillMaxSize().statusBarsPadding().imePadding()) {
        BackBar(onBack)
        ScreenTitle(stringResource(R.string.new_text), Modifier.padding(start = 20.dp, end = 20.dp, top = 6.dp, bottom = 12.dp))
        ToField(query, { query = it }, onDone = { typed?.let { choose(ContactHit(formatAddress(context, it), it, null)) } })
        if (picked.isNotEmpty()) {
            FlowRow(
                Modifier.padding(horizontal = 16.dp, vertical = 8.dp),
                horizontalArrangement = Arrangement.spacedBy(8.dp),
            ) {
                picked.forEach { hit -> RecipientChip(hit.name) { picked = picked - hit } }
            }
        }
        error?.let { DangerText(stringResource(it), Modifier.padding(horizontal = 20.dp, vertical = 8.dp)) }
        LazyColumn(Modifier.weight(1f).padding(top = 8.dp), contentPadding = PaddingValues(bottom = 24.dp)) {
            if (typed != null) {
                item(key = "typed") {
                    val name = formatAddress(context, typed)
                    ContactRow(ContactHit(stringResource(R.string.send_to_number, name), typed, null), name, null, ::choose) {
                        add(ContactHit(name, typed, null))
                    }
                }
            }
            val list = contacts.orEmpty()
            items(list.size, key = { "${list[it].address}#$it" }) { index ->
                val hit = list[index]
                ContactRow(hit, hit.name, formatAddress(context, hit.address), ::choose) { add(hit) }
            }
            if (contacts?.isEmpty() == true && typed == null) {
                item(key = "empty") {
                    Text(
                        stringResource(R.string.contacts_empty), Modifier.padding(horizontal = 20.dp, vertical = 16.dp),
                        style = MaterialTheme.typography.bodySmall, color = colors.muted,
                    )
                }
            }
        }
        if (picked.isNotEmpty()) {
            PrimaryButton(
                stringResource(R.string.next), { open(picked.map { it.address }) },
                Modifier.navigationBarsPadding().padding(start = 24.dp, end = 24.dp, bottom = 12.dp),
            )
        }
    }
}

@Composable
private fun ToField(query: String, onChange: (String) -> Unit, onDone: () -> Unit) {
    val colors = LintumiTheme.colors
    val style = MaterialTheme.typography.bodyMedium
    val focus = remember { FocusRequester() }
    LaunchedEffect(Unit) { focus.requestFocus() }
    BasicTextField(
        query, onChange, Modifier.padding(horizontal = 16.dp).fillMaxWidth().focusRequester(focus), singleLine = true,
        textStyle = style.copy(color = colors.foreground), cursorBrush = SolidColor(colors.primary),
        keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Words, imeAction = ImeAction.Done),
        keyboardActions = KeyboardActions(onDone = { onDone() }),
        decorationBox = { field ->
            Row(
                Modifier.heightIn(min = 48.dp).clip(CircleShape).background(colors.mist).padding(horizontal = 18.dp),
                horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically,
            ) {
                Text(stringResource(R.string.to_label), color = colors.muted, style = style)
                Box(Modifier.weight(1f)) {
                    if (query.isEmpty()) Text(stringResource(R.string.to_hint), color = colors.muted, style = style)
                    field()
                }
            }
        },
    )
}

@Composable
private fun ContactRow(hit: ContactHit, name: String, detail: String?, onChoose: (ContactHit) -> Unit, onAdd: () -> Unit) {
    val colors = LintumiTheme.colors
    Row(
        Modifier
            .fillMaxWidth()
            .clickable { onChoose(hit.copy(name = name)) }
            .padding(start = 16.dp, end = 10.dp, top = 8.dp, bottom = 8.dp),
        horizontalArrangement = Arrangement.spacedBy(14.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        Avatar(name, photo = hit.photo)
        Column(Modifier.weight(1f)) {
            Text(
                hit.name, style = MaterialTheme.typography.bodyLarge, fontWeight = FontWeight.Medium,
                maxLines = 1, overflow = TextOverflow.Ellipsis,
            )
            // Contacts without a name come back with the number in its place.
            if (detail != null && detail != hit.name) Text(detail, style = MaterialTheme.typography.bodySmall, color = colors.muted)
        }
        RoundIconButton(Icons.Outlined.GroupAdd, stringResource(R.string.add_to_group, name), onAdd, ink = colors.muted)
    }
}

@Composable
private fun RecipientChip(name: String, onRemove: () -> Unit) {
    val colors = LintumiTheme.colors
    val label = stringResource(R.string.remove_recipient, name)
    Row(
        Modifier
            .minimumInteractiveComponentSize()
            .clip(CircleShape)
            .background(colors.soft)
            .clickable(role = Role.Button, onClickLabel = label, onClick = onRemove)
            .padding(start = 14.dp, end = 10.dp, top = 8.dp, bottom = 8.dp),
        horizontalArrangement = Arrangement.spacedBy(6.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        Text(name, style = MaterialTheme.typography.labelMedium, color = colors.primary, maxLines = 1)
        Icon(Icons.Outlined.Close, null, Modifier.size(16.dp), tint = colors.primary)
    }
}

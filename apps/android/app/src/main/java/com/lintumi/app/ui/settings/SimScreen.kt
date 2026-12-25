package com.lintumi.app.ui.settings

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Check
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.minimumInteractiveComponentSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import com.lintumi.app.R
import com.lintumi.app.core.MAX_SIM_LABEL
import com.lintumi.app.core.SimBook
import com.lintumi.app.core.SimColor
import com.lintumi.app.core.SimLine
import com.lintumi.app.core.isSimNumber
import com.lintumi.app.ui.LocalServices
import com.lintumi.app.ui.components.BackBar
import com.lintumi.app.ui.components.DangerText
import com.lintumi.app.ui.components.FormField
import com.lintumi.app.ui.components.PrimaryButton
import com.lintumi.app.ui.components.ScreenTitle
import com.lintumi.app.ui.components.SimGlyph
import com.lintumi.app.ui.components.shade
import com.lintumi.app.ui.components.simBook
import com.lintumi.app.ui.format.formatAddress
import com.lintumi.app.ui.runCatchingApp
import com.lintumi.app.ui.theme.LintumiTheme
import kotlinx.coroutines.launch

@Composable
internal fun SimRow(line: SimLine, book: SimBook, onClick: () -> Unit) {
    val colors = LintumiTheme.colors
    val context = LocalContext.current
    Row(
        Modifier
            .fillMaxWidth()
            .clickable(role = Role.Button, onClick = onClick)
            .heightIn(min = 64.dp)
            .padding(horizontal = 24.dp, vertical = 10.dp),
        horizontalArrangement = Arrangement.spacedBy(14.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        Box(Modifier.size(40.dp).clip(CircleShape).background(line.color.shade().copy(alpha = 0.12f)), contentAlignment = Alignment.Center) {
            SimGlyph(line, size = 20.dp)
        }
        Column(Modifier.weight(1f)) {
            Text(book.name(line), style = MaterialTheme.typography.titleMedium)
            Text(
                listOfNotNull("SIM ${line.slot}", line.carrier, line.number?.let { formatAddress(context, it) }).joinToString(" · "),
                style = MaterialTheme.typography.bodySmall, color = colors.muted,
            )
        }
    }
}

@Composable
fun SimScreen(subscriptionId: Int, onBack: () -> Unit) {
    val sims = LocalServices.current.sims
    val book = simBook()
    val line = book.find(subscriptionId) ?: return
    val scope = rememberCoroutineScope()
    var label by rememberSaveable { mutableStateOf(line.label.orEmpty()) }
    var number by rememberSaveable { mutableStateOf(line.number.orEmpty()) }
    var color by rememberSaveable { mutableStateOf(line.color) }
    var error by remember { mutableStateOf<Int?>(null) }
    val valid = number.isBlank() || isSimNumber(number.trim())

    Column(Modifier.fillMaxSize().statusBarsPadding().imePadding()) {
        BackBar(onBack)
        Column(
            Modifier.weight(1f).verticalScroll(rememberScrollState()).padding(start = 24.dp, end = 24.dp, top = 8.dp, bottom = 16.dp),
            verticalArrangement = Arrangement.spacedBy(16.dp),
        ) {
            ScreenTitle(book.name(line))
            Text(stringResource(R.string.sim_edit_text), style = MaterialTheme.typography.bodyMedium, color = LintumiTheme.colors.muted)
            FormField(
                label, { label = it.take(MAX_SIM_LABEL).dropLastWhile(Char::isHighSurrogate) }, stringResource(R.string.sim_name),
                keyboard = KeyboardOptions(capitalization = KeyboardCapitalization.Words, imeAction = ImeAction.Next),
            )
            FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                for (name in listOf(stringResource(R.string.sim_personal), stringResource(R.string.sim_work))) Suggestion(name) { label = name }
            }
            FormField(
                number, { number = it }, stringResource(R.string.sim_number),
                keyboard = KeyboardOptions(keyboardType = KeyboardType.Phone, imeAction = ImeAction.Done),
                hint = if (valid) null else stringResource(R.string.sim_number_invalid), isError = !valid,
            )
            Text(stringResource(R.string.sim_color), style = MaterialTheme.typography.titleSmall)
            ColorChoice(color) { color = it }
            error?.let { DangerText(stringResource(it)) }
        }
        PrimaryButton(
            stringResource(R.string.save),
            {
                scope.launch {
                    error = runCatchingApp { sims.edit(subscriptionId, label.trim().ifEmpty { null }, number.trim().ifEmpty { null }, color) }
                    if (error == null) onBack()
                }
            },
            Modifier.navigationBarsPadding().padding(start = 24.dp, end = 24.dp, top = 8.dp, bottom = 12.dp), enabled = valid,
        )
    }
}

@Composable
private fun Suggestion(name: String, onClick: () -> Unit) {
    val colors = LintumiTheme.colors
    Box(
        Modifier
            .minimumInteractiveComponentSize()
            .clip(CircleShape)
            .background(colors.soft)
            .clickable(role = Role.Button, onClick = onClick)
            .padding(horizontal = 16.dp, vertical = 8.dp),
    ) { Text(name, style = MaterialTheme.typography.labelMedium, color = colors.primary) }
}

@Composable
private fun ColorChoice(current: SimColor, onPick: (SimColor) -> Unit) {
    Row(Modifier.selectableGroup(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        SimColor.entries.forEach { color ->
            val name = stringResource(
                when (color) {
                    SimColor.Blue -> R.string.color_blue
                    SimColor.Violet -> R.string.color_violet
                    SimColor.Pink -> R.string.color_pink
                    SimColor.Green -> R.string.color_green
                    SimColor.Gray -> R.string.color_gray
                },
            )
            Box(
                Modifier
                    .size(48.dp)
                    .clip(CircleShape)
                    .selectable(color == current, role = Role.RadioButton) { onPick(color) }
                    .semantics { contentDescription = name },
                contentAlignment = Alignment.Center,
            ) {
                Box(Modifier.size(36.dp).clip(CircleShape).background(color.shade()), contentAlignment = Alignment.Center) {
                    if (color == current) Icon(Icons.Outlined.Check, null, Modifier.size(20.dp), tint = LintumiTheme.colors.background)
                }
            }
        }
    }
}

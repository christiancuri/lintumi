package com.lintumi.app.ui.conversation

import android.telephony.SubscriptionManager
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.AddPhotoAlternate
import androidx.compose.material.icons.outlined.ArrowUpward
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.minimumInteractiveComponentSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import com.lintumi.app.R
import com.lintumi.app.ui.components.DangerText
import com.lintumi.app.ui.components.RoundIconButton
import com.lintumi.app.ui.runCatchingApp
import com.lintumi.app.ui.theme.LintumiTheme
import com.lintumi.app.ui.theme.meta
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

private const val MAX_FILES = 10

@Composable
fun Composer(model: ConversationViewModel, lastSim: Int?, placeholder: String) {
    val context = LocalContext.current
    val colors = LintumiTheme.colors
    val scope = rememberCoroutineScope()
    val style = MaterialTheme.typography.bodyMedium
    val picker = rememberLauncherForActivityResult(ActivityResultContracts.PickMultipleVisualMedia(MAX_FILES)) { uris ->
        scope.launch {
            runCatchingApp {
                model.attachments += withContext(Dispatchers.IO) { uris.map { readAttachment(context, it) } }
            }
        }
    }
    val sim = model.simSlot(lastSim, remember { SubscriptionManager.getDefaultSmsSubscriptionId() })
    val ready = model.text.isNotBlank() || model.attachments.isNotEmpty()

    Column(Modifier.navigationBarsPadding().padding(start = 12.dp, end = 12.dp, top = 10.dp, bottom = 10.dp)) {
        model.error?.let { DangerText(stringResource(it), Modifier.padding(start = 12.dp, end = 12.dp, bottom = 8.dp)) }
        if (model.attachments.isNotEmpty()) {
            Row(
                Modifier.horizontalScroll(rememberScrollState()).padding(start = 8.dp, end = 8.dp, bottom = 10.dp),
                horizontalArrangement = Arrangement.spacedBy(8.dp),
            ) {
                model.attachments.toList().forEach { file -> PickedAttachment(file) { model.attachments.remove(file) } }
            }
        }
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.Bottom) {
            BasicTextField(
                model.text, model::type, Modifier.weight(1f), maxLines = 6,
                textStyle = style.copy(color = colors.foreground), cursorBrush = SolidColor(colors.primary),
                keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Sentences),
                decorationBox = { field ->
                    Row(
                        Modifier.heightIn(min = 52.dp).clip(RoundedCornerShape(26.dp)).background(colors.mist).padding(horizontal = 2.dp),
                        verticalAlignment = Alignment.Bottom,
                    ) {
                        RoundIconButton(
                            Icons.Outlined.AddPhotoAlternate, stringResource(R.string.attach),
                            { picker.launch(PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageAndVideo)) },
                            Modifier.padding(vertical = 2.dp), ink = colors.muted,
                        )
                        Box(Modifier.weight(1f).padding(vertical = 15.dp)) {
                            if (model.text.isEmpty()) {
                                Text(placeholder, color = colors.muted, style = style, maxLines = 1, overflow = TextOverflow.Ellipsis)
                            }
                            field()
                        }
                        if (sim != null) SimChip(sim) { model.nextSim(sim) } else Box(Modifier.width(14.dp))
                    }
                },
            )
            RoundIconButton(
                Icons.Outlined.ArrowUpward, stringResource(R.string.send), { model.send(sim) },
                size = 52.dp, field = colors.primary, ink = colors.onPrimary, enabled = ready,
            )
        }
    }
}

@Composable
private fun SimChip(slot: Int, onClick: () -> Unit) {
    val colors = LintumiTheme.colors
    val label = stringResource(R.string.sim_choose, slot)
    Box(
        Modifier
            .padding(start = 8.dp, end = 1.dp, top = 2.dp, bottom = 2.dp)
            .minimumInteractiveComponentSize()
            .height(44.dp)
            .clip(CircleShape)
            .background(colors.raised)
            .clickable(role = Role.Button, onClick = onClick)
            .semantics { contentDescription = label }
            .padding(horizontal = 14.dp),
        contentAlignment = Alignment.Center,
    ) {
        Text(
            stringResource(R.string.sim_label, slot), Modifier.clearAndSetSemantics {},
            style = MaterialTheme.typography.meta, fontWeight = FontWeight.SemiBold, maxLines = 1,
        )
    }
}

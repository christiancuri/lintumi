package com.lintumi.app.ui.devices

import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Add
import androidx.compose.material.icons.outlined.Language
import androidx.compose.material.icons.outlined.LaptopMac
import androidx.compose.material.icons.outlined.LaptopWindows
import androidx.compose.material.icons.outlined.Lock
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.withStyle
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.LifecycleResumeEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.journeyapps.barcodescanner.ScanContract
import com.journeyapps.barcodescanner.ScanOptions
import com.lintumi.app.R
import com.lintumi.app.core.AccountState
import com.lintumi.app.core.LinkedDevice
import com.lintumi.app.core.PairingRequest
import com.lintumi.app.ui.LocalServices
import com.lintumi.app.ui.components.BackBar
import com.lintumi.app.ui.components.ConfirmDialog
import com.lintumi.app.ui.components.DangerText
import com.lintumi.app.ui.components.PrimaryButton
import com.lintumi.app.ui.components.ScreenTitle
import com.lintumi.app.ui.components.SecondaryButton
import com.lintumi.app.ui.format.Times
import com.lintumi.app.ui.format.rememberNow
import com.lintumi.app.ui.format.rememberTimes
import com.lintumi.app.ui.runCatchingApp
import com.lintumi.app.ui.theme.LintumiTheme
import kotlinx.coroutines.launch

@Composable
fun DevicesScreen(onBack: () -> Unit, onAuth: (register: Boolean) -> Unit, onConsent: () -> Unit) {
    val services = LocalServices.current
    val remote = services.remote
    val settings by services.settings.settings.collectAsStateWithLifecycle()
    val account by remote.account.collectAsStateWithLifecycle()
    val devices by remote.devices.collectAsStateWithLifecycle()
    val lastSync by remote.lastSyncAt.collectAsStateWithLifecycle()
    val scope = rememberCoroutineScope()
    val now = rememberNow()
    val times = rememberTimes()
    val signedIn = account is AccountState.SignedIn
    val consented = settings.consent.given
    var busy by remember { mutableStateOf(false) }
    var error by remember { mutableStateOf<Int?>(null) }
    var pairing by remember { mutableStateOf<PairingRequest?>(null) }
    var unlinking by remember { mutableStateOf<LinkedDevice?>(null) }

    fun run(block: suspend () -> Unit) {
        if (busy) return
        busy = true
        error = null
        scope.launch {
            try {
                error = runCatchingApp(block = block)
            } finally {
                busy = false
            }
        }
    }

    val prompt = stringResource(R.string.link_scan_prompt)
    val scanner = rememberLauncherForActivityResult(ScanContract()) { result ->
        result.contents?.let { text -> run { pairing = remote.readPairing(text) } }
    }
    LifecycleResumeEffect(signedIn) {
        // Quiet on purpose: the list from last time stays when there is no connection.
        val refresh = scope.launch { if (signedIn) runCatchingApp { remote.refreshDevices() } }
        onPauseOrDispose { refresh.cancel() }
    }

    Column(Modifier.fillMaxSize().statusBarsPadding().navigationBarsPadding()) {
        BackBar(onBack)
        Column(Modifier.weight(1f).verticalScroll(rememberScrollState()).padding(start = 24.dp, end = 24.dp, top = 8.dp, bottom = 16.dp)) {
            ScreenTitle(stringResource(R.string.linked_devices))
            Text(
                stringResource(if (account is AccountState.SignedOut) R.string.devices_signed_out else R.string.devices_text),
                Modifier.padding(top = 10.dp, bottom = 16.dp), color = LintumiTheme.colors.muted,
            )
            if (signedIn) {
                val linked = devices.filter { !it.current }
                linked.forEach { device -> DeviceRow(device, now, times, enabled = !busy) { unlinking = device } }
                if (linked.isEmpty()) {
                    Text(stringResource(R.string.devices_empty), Modifier.padding(vertical = 14.dp), style = MaterialTheme.typography.titleMedium)
                }
                if (!consented) {
                    Text(stringResource(R.string.sync_off_title), Modifier.padding(top = 14.dp), style = MaterialTheme.typography.titleMedium)
                    Text(stringResource(R.string.sync_off_text), style = MaterialTheme.typography.bodySmall, color = LintumiTheme.colors.muted)
                } else if (linked.isNotEmpty()) {
                    LastSync(lastSync, now, times, enabled = !busy) { run { remote.syncNow() } }
                }
            }
            EncryptedCard(Modifier.padding(top = 20.dp))
        }
        Column(Modifier.padding(start = 24.dp, end = 24.dp, top = 8.dp, bottom = 16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            error?.let { DangerText(stringResource(it), Modifier.padding(bottom = 4.dp)) }
            if (signedIn && !consented) {
                PrimaryButton(stringResource(R.string.sync_off_action), onConsent)
            } else if (signedIn) {
                PrimaryButton(
                    stringResource(R.string.link_device),
                    {
                        error = null
                        scanner.launch(
                            ScanOptions().setDesiredBarcodeFormats(ScanOptions.QR_CODE).setPrompt(prompt).setBeepEnabled(false).setOrientationLocked(false),
                        )
                    },
                    icon = Icons.Outlined.Add, busy = busy,
                )
            } else if (account is AccountState.SignedOut) {
                PrimaryButton(stringResource(R.string.create_account), { onAuth(true) })
                SecondaryButton(stringResource(R.string.sign_in), { onAuth(false) })
            }
        }
    }

    pairing?.let { request ->
        ConfirmDialog(
            stringResource(R.string.link_confirm_title, request.name), stringResource(R.string.link_confirm_text),
            stringResource(R.string.link_confirm), onDismiss = { pairing = null },
            onConfirm = {
                pairing = null
                run {
                    remote.approve(request)
                    remote.refreshDevices()
                }
            },
        )
    }
    unlinking?.let { device ->
        ConfirmDialog(
            stringResource(R.string.unlink_title, device.name), stringResource(R.string.unlink_text),
            stringResource(R.string.unlink), danger = true, onDismiss = { unlinking = null },
            onConfirm = {
                unlinking = null
                run { remote.unlink(device.id) }
            },
        )
    }
}

@Composable
private fun DeviceRow(device: LinkedDevice, now: Long, times: Times, enabled: Boolean, onUnlink: () -> Unit) {
    val colors = LintumiTheme.colors
    val (icon, app) = when (device.kind) {
        "macos" -> Icons.Outlined.LaptopMac to R.string.device_mac
        "windows" -> Icons.Outlined.LaptopWindows to R.string.device_windows
        else -> Icons.Outlined.Language to null
    }
    val active = times.active(device.lastSeenAt, now)
    val unlink = stringResource(R.string.unlink_device, device.name)
    Row(
        Modifier.fillMaxWidth().padding(vertical = 14.dp),
        horizontalArrangement = Arrangement.spacedBy(14.dp), verticalAlignment = Alignment.CenterVertically,
    ) {
        Box(Modifier.size(46.dp).clip(RoundedCornerShape(15.dp)).background(colors.soft), contentAlignment = Alignment.Center) {
            Icon(icon, null, Modifier.size(23.dp), tint = colors.primary)
        }
        Column(Modifier.weight(1f)) {
            Text(device.name, style = MaterialTheme.typography.titleMedium)
            Text(
                if (app != null) stringResource(app, active) else times.capitalized(active),
                style = MaterialTheme.typography.bodySmall, color = colors.muted,
            )
        }
        TextButton(onUnlink, Modifier.semantics { contentDescription = unlink }, enabled = enabled, contentPadding = PaddingValues(horizontal = 8.dp)) {
            Text(stringResource(R.string.unlink), color = colors.danger, style = MaterialTheme.typography.labelMedium)
        }
    }
    HorizontalDivider(color = colors.border)
}

@Composable
private fun LastSync(at: Long?, now: Long, times: Times, enabled: Boolean, onSync: () -> Unit) {
    val colors = LintumiTheme.colors
    Row(Modifier.fillMaxWidth().padding(top = 6.dp), verticalAlignment = Alignment.CenterVertically) {
        Text(
            if (at == null) stringResource(R.string.last_sync_never) else stringResource(R.string.last_sync, times.ago(at, now)),
            Modifier.weight(1f), style = MaterialTheme.typography.bodySmall, color = colors.muted,
        )
        TextButton(onSync, enabled = enabled, contentPadding = PaddingValues(horizontal = 8.dp)) {
            Text(stringResource(R.string.sync_now), color = colors.primary, style = MaterialTheme.typography.labelMedium)
        }
    }
}

@Composable
private fun EncryptedCard(modifier: Modifier = Modifier) {
    val colors = LintumiTheme.colors
    Row(
        modifier.fillMaxWidth().clip(RoundedCornerShape(20.dp)).background(colors.mist).padding(18.dp),
        horizontalArrangement = Arrangement.spacedBy(14.dp),
    ) {
        Icon(Icons.Outlined.Lock, null, Modifier.size(22.dp), tint = colors.primary)
        Text(
            buildAnnotatedString {
                withStyle(SpanStyle(fontWeight = FontWeight.SemiBold)) { append(stringResource(R.string.devices_encrypted_title)) }
                append(' ')
                append(stringResource(R.string.devices_encrypted_text))
            },
            style = MaterialTheme.typography.bodySmall,
        )
    }
}

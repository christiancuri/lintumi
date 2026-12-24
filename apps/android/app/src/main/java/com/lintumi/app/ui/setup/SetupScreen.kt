package com.lintumi.app.ui.setup

import android.annotation.SuppressLint
import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.os.SystemClock
import android.provider.Settings
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Bolt
import androidx.compose.material.icons.outlined.Check
import androidx.compose.material.icons.outlined.Contacts
import androidx.compose.material.icons.outlined.Inbox
import androidx.compose.material.icons.outlined.Notifications
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalWindowInfo
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.core.net.toUri
import androidx.lifecycle.compose.LifecycleResumeEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.lintumi.app.R
import com.lintumi.app.core.AccountState
import com.lintumi.app.ui.LocalPhoneSetup
import com.lintumi.app.ui.LocalServices
import com.lintumi.app.ui.components.PrimaryButton
import com.lintumi.app.ui.components.SystemBarIcons
import com.lintumi.app.ui.theme.BrandTeal
import com.lintumi.app.ui.theme.LintumiTheme
import kotlinx.coroutines.launch

@Composable
fun SetupScreen(onDone: () -> Unit) {
    val context = LocalContext.current
    val phone = LocalPhoneSetup.current
    val colors = LintumiTheme.colors
    val account by LocalServices.current.remote.account.collectAsStateWithLifecycle()
    var state by remember { mutableStateOf(phone.read(context)) }
    var skipped by rememberSaveable { mutableStateOf(emptyList<SetupStep>()) }
    var askedAt by remember { mutableLongStateOf(0L) }
    val refresh = { state = phone.read(context) }
    LifecycleResumeEffect(phone) {
        refresh()
        onPauseOrDispose {}
    }

    val requestRole = rememberSmsRoleRequest(refresh)
    val permissions = rememberLauncherForActivityResult(ActivityResultContracts.RequestMultiplePermissions()) { granted ->
        if (granted.values.any { !it } && SystemClock.elapsedRealtime() - askedAt < NO_DIALOG_MS) {
            context.open(Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, "package:${context.packageName}".toUri()))
        }
        refresh()
    }
    val next = state.next(skipped.toSet())
    fun act() {
        when (next) {
            SetupStep.Sms -> requestRole()
            SetupStep.Notifications, SetupStep.Contacts -> {
                askedAt = SystemClock.elapsedRealtime()
                permissions.launch(phone.missing(context, next))
            }
            SetupStep.Background -> context.askToRunInBackground()
            null -> onDone()
        }
    }

    // The header is teal in both themes, so the status bar icons are always light here.
    SystemBarIcons(darkStatusIcons = false, darkNavigationIcons = !colors.isDark)
    Column(Modifier.fillMaxSize()) {
        Column(Modifier.weight(1f).verticalScroll(rememberScrollState())) {
            Header()
            Column(Modifier.padding(start = 24.dp, end = 24.dp, top = 12.dp, bottom = 16.dp)) {
                if (account is AccountState.SignedIn) {
                    StepRow(Icons.Outlined.Check, R.string.setup_signed_in, R.string.setup_signed_in_text, done = true)
                }
                state.steps.forEach { step ->
                    val done = step in state.done
                    when (step) {
                        SetupStep.Sms -> StepRow(Icons.Outlined.Inbox, R.string.setup_sms, R.string.setup_sms_text, done)
                        SetupStep.Notifications ->
                            StepRow(Icons.Outlined.Notifications, R.string.setup_notifications, R.string.setup_notifications_text, done)
                        SetupStep.Contacts -> StepRow(Icons.Outlined.Contacts, R.string.setup_contacts, R.string.setup_contacts_text, done)
                        SetupStep.Background -> StepRow(Icons.Outlined.Bolt, R.string.setup_background, R.string.setup_background_text, done)
                    }
                }
                Text(
                    stringResource(R.string.setup_rcs), Modifier.padding(top = 16.dp),
                    style = MaterialTheme.typography.bodySmall, color = colors.muted,
                )
            }
        }
        Column(Modifier.navigationBarsPadding().padding(start = 24.dp, end = 24.dp, top = 8.dp, bottom = 12.dp)) {
            PrimaryButton(
                stringResource(
                    when (next) {
                        SetupStep.Sms -> R.string.setup_action_sms
                        SetupStep.Notifications -> R.string.setup_action_notifications
                        SetupStep.Contacts -> R.string.setup_action_contacts
                        SetupStep.Background -> R.string.setup_action_background
                        null -> R.string.setup_action_finish
                    },
                ),
                onClick = ::act,
            )
            if (next != null && !next.required) {
                TextButton({ skipped = skipped + next }, Modifier.fillMaxWidth().padding(top = 4.dp).heightIn(min = 48.dp)) {
                    Text(stringResource(R.string.setup_skip), color = colors.muted, style = MaterialTheme.typography.labelLarge)
                }
            }
        }
    }
}

@Composable
private fun Header() {
    val window = LocalWindowInfo.current.containerSize.height
    val height = with(LocalDensity.current) { (window * 0.4f).toDp() }.coerceIn(280.dp, 372.dp)
    Box(Modifier.fillMaxWidth().heightIn(min = height).background(BrandTeal)) {
        Image(
            painterResource(R.drawable.ic_bird), null,
            Modifier.align(Alignment.TopEnd).statusBarsPadding().size(height * 0.6f),
        )
        Text(
            stringResource(R.string.setup_title),
            Modifier
                .align(Alignment.BottomStart)
                .statusBarsPadding()
                .padding(start = 24.dp, end = 24.dp, top = height * 0.4f, bottom = 24.dp)
                .widthIn(max = 290.dp)
                .semantics { heading() },
            style = MaterialTheme.typography.displayMedium, color = Color.White,
        )
    }
}

@Composable
private fun StepRow(icon: ImageVector, title: Int, text: Int, done: Boolean) {
    val colors = LintumiTheme.colors
    Row(
        Modifier.fillMaxWidth().semantics(mergeDescendants = true) {}.padding(vertical = 14.dp),
        horizontalArrangement = Arrangement.spacedBy(14.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Box(
            Modifier.size(40.dp).clip(CircleShape).background(if (done) colors.primary else colors.soft),
            contentAlignment = Alignment.Center,
        ) {
            Icon(
                if (done) Icons.Outlined.Check else icon, if (done) stringResource(R.string.setup_done) else null,
                Modifier.size(20.dp), tint = if (done) colors.onPrimary else colors.primary,
            )
        }
        Column(Modifier.weight(1f)) {
            Text(stringResource(title), style = MaterialTheme.typography.titleMedium)
            Text(stringResource(text), style = MaterialTheme.typography.bodySmall, color = colors.muted)
        }
    }
    HorizontalDivider(color = colors.border)
}

/** Sending what the web asks for is the core of the app, and Doze would hold it back. */
@SuppressLint("BatteryLife")
private fun Context.askToRunInBackground() {
    try {
        startActivity(Intent(Settings.ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS, "package:$packageName".toUri()))
    } catch (_: ActivityNotFoundException) {
        open(Intent(Settings.ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS))
    }
}

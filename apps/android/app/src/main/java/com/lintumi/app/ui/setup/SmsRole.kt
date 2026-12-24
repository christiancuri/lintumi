package com.lintumi.app.ui.setup

import android.app.Activity
import android.app.role.RoleManager
import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.os.SystemClock
import android.provider.Settings
import android.provider.Telephony
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.material3.AlertDialog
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
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import com.lintumi.app.R
import com.lintumi.app.ui.theme.LintumiTheme
import kotlinx.coroutines.launch

private const val GOOGLE_MESSAGES = "com.google.android.apps.messaging"

/** A system dialog the user turned down for good returns at once, without showing anything. */
internal const val NO_DIALOG_MS = 400L

/**
 * Asks to become the SMS app. When Google Messages has the job now, it first tells the user to
 * turn RCS off there, because that is no longer possible after the switch.
 */
@Composable
fun rememberSmsRoleRequest(onResult: () -> Unit): () -> Unit {
    val context = LocalContext.current
    var explainRcs by rememberSaveable { mutableStateOf(false) }
    var askedAt by remember { mutableLongStateOf(0L) }
    val launcher = rememberLauncherForActivityResult(ActivityResultContracts.StartActivityForResult()) { result ->
        if (result.resultCode != Activity.RESULT_OK && SystemClock.elapsedRealtime() - askedAt < NO_DIALOG_MS) {
            context.open(Intent(Settings.ACTION_MANAGE_DEFAULT_APPS_SETTINGS))
        }
        onResult()
    }
    fun request() {
        askedAt = SystemClock.elapsedRealtime()
        launcher.launch(context.getSystemService(RoleManager::class.java).createRequestRoleIntent(RoleManager.ROLE_SMS))
    }
    if (explainRcs) {
        AlertDialog(
            onDismissRequest = { explainRcs = false },
            containerColor = LintumiTheme.colors.raised,
            title = { Text(stringResource(R.string.setup_rcs_title), style = MaterialTheme.typography.headlineSmall) },
            text = {
                Text(stringResource(R.string.setup_rcs_text), style = MaterialTheme.typography.bodyMedium, color = LintumiTheme.colors.muted)
            },
            confirmButton = {
                TextButton({ explainRcs = false; request() }) { Text(stringResource(R.string.setup_rcs_continue)) }
            },
            dismissButton = {
                TextButton({ context.packageManager.getLaunchIntentForPackage(GOOGLE_MESSAGES)?.let(context::open) }) {
                    Text(stringResource(R.string.setup_rcs_open))
                }
            },
        )
    }
    return { if (Telephony.Sms.getDefaultSmsPackage(context) == GOOGLE_MESSAGES) explainRcs = true else request() }
}

internal fun Context.open(intent: Intent) {
    try {
        startActivity(intent)
    } catch (_: ActivityNotFoundException) {
        // Some phones leave out a settings page; there is nothing better to open.
    }
}

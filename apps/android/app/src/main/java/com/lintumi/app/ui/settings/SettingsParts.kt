package com.lintumi.app.ui.settings

import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import com.lintumi.app.R
import com.lintumi.app.ui.LocalServices
import com.lintumi.app.ui.components.ConfirmDialog
import com.lintumi.app.ui.components.DangerText
import com.lintumi.app.ui.components.FormField
import com.lintumi.app.ui.components.PasswordField
import com.lintumi.app.ui.googleIdToken
import com.lintumi.app.ui.runCatchingApp
import com.lintumi.app.ui.theme.LintumiTheme
import kotlinx.coroutines.launch

@Composable
internal fun SettingRow(title: String, value: String? = null, danger: Boolean = false, onClick: (() -> Unit)? = null) {
    val colors = LintumiTheme.colors
    Column(
        Modifier
            .fillMaxWidth()
            .then(if (onClick != null) Modifier.clickable(role = Role.Button, onClick = onClick) else Modifier)
            .heightIn(min = 56.dp)
            .padding(horizontal = 24.dp, vertical = 10.dp),
        verticalArrangement = Arrangement.Center,
    ) {
        Text(title, style = MaterialTheme.typography.titleMedium, color = if (danger) colors.danger else colors.foreground)
        value?.let { Text(it, style = MaterialTheme.typography.bodySmall, color = colors.muted) }
    }
}

@Composable
internal fun SectionTitle(text: String) {
    Column {
        HorizontalDivider(Modifier.padding(top = 10.dp), color = LintumiTheme.colors.border)
        Text(
            text, Modifier.padding(start = 24.dp, end = 24.dp, top = 18.dp, bottom = 4.dp).semantics { heading() },
            style = MaterialTheme.typography.titleSmall, color = LintumiTheme.colors.muted,
        )
    }
}

@Composable
internal fun <T> ChoiceDialog(
    title: String, choices: List<T>, current: T, name: @Composable (T) -> String, onClose: () -> Unit, onPick: (T) -> Unit,
) {
    val colors = LintumiTheme.colors
    AlertDialog(
        onDismissRequest = onClose,
        containerColor = colors.raised,
        title = { Text(title, style = MaterialTheme.typography.headlineSmall) },
        text = {
            Column(Modifier.selectableGroup()) {
                choices.forEach { choice ->
                    Row(
                        Modifier
                            .fillMaxWidth()
                            .selectable(choice == current, role = Role.RadioButton) { onClose(); onPick(choice) }
                            .heightIn(min = 52.dp),
                        horizontalArrangement = Arrangement.spacedBy(14.dp), verticalAlignment = Alignment.CenterVertically,
                    ) {
                        RadioButton(choice == current, onClick = null)
                        Text(name(choice), style = MaterialTheme.typography.bodyLarge, color = colors.foreground)
                    }
                }
            }
        },
        confirmButton = { TextButton(onClose) { Text(stringResource(R.string.cancel), color = colors.foreground) } },
    )
}

@Composable
internal fun ServerDialog(current: String, onClose: () -> Unit, onSave: (String) -> Unit) {
    var url by rememberSaveable { mutableStateOf(current) }
    val valid = url.startsWith("http://") || url.startsWith("https://")
    AlertDialog(
        onDismissRequest = onClose,
        containerColor = LintumiTheme.colors.raised,
        title = { Text(stringResource(R.string.settings_server), style = MaterialTheme.typography.headlineSmall) },
        text = {
            FormField(
                url, { url = it.trim() }, stringResource(R.string.settings_server), keyboard = KeyboardOptions(keyboardType = KeyboardType.Uri),
                hint = if (valid) null else stringResource(R.string.settings_server_invalid), isError = !valid,
            )
        },
        confirmButton = {
            TextButton({ onClose(); onSave(url.trimEnd('/')) }, enabled = valid) { Text(stringResource(R.string.save)) }
        },
        dismissButton = { TextButton(onClose) { Text(stringResource(R.string.cancel)) } },
    )
}

@Composable
internal fun DeleteAccountDialog(google: Boolean, onClose: () -> Unit) {
    val context = LocalContext.current
    val remote = LocalServices.current.remote
    val scope = rememberCoroutineScope()
    var password by remember { mutableStateOf("") }
    var busy by remember { mutableStateOf(false) }
    var error by remember { mutableStateOf<Int?>(null) }
    fun submit() {
        if (busy || !google && password.isEmpty()) return
        busy = true
        scope.launch {
            var done = true
            error = runCatchingApp {
                if (google) {
                    val token = googleIdToken(context)
                    token?.let { remote.deleteGoogleAccount(it) }
                    done = token != null
                } else {
                    remote.deleteAccount(password)
                }
            }
            busy = false
            if (done && error == null) onClose()
        }
    }
    ConfirmDialog(
        stringResource(R.string.delete_account_title),
        stringResource(R.string.delete_account_text) + " " +
            stringResource(if (google) R.string.delete_account_google else R.string.delete_account_password),
        stringResource(R.string.delete_account),
        onConfirm = ::submit, onDismiss = { if (!busy) onClose() }, danger = true, confirmEnabled = !busy && (google || password.isNotEmpty()),
    ) {
        if (!google) PasswordField(password, { password = it }, new = false, isError = error != null, onDone = ::submit)
        // Here only the password can be wrong, so the text about the email would confuse.
        error?.let { DangerText(stringResource(if (it == R.string.error_credentials) R.string.error_password else it)) }
    }
}

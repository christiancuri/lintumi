package com.lintumi.app.ui.settings

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.lintumi.app.BuildConfig
import com.lintumi.app.R
import com.lintumi.app.core.AccountState
import com.lintumi.app.core.AppSettings
import com.lintumi.app.core.Language
import com.lintumi.app.core.ThemeMode
import com.lintumi.app.ui.LocalServices
import com.lintumi.app.ui.components.BackBar
import com.lintumi.app.ui.components.ConfirmDialog
import com.lintumi.app.ui.components.DangerText
import com.lintumi.app.ui.components.ScreenTitle
import com.lintumi.app.ui.components.open
import com.lintumi.app.ui.components.simBook
import com.lintumi.app.ui.runCatchingApp
import com.lintumi.app.ui.theme.LintumiTheme
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch

private enum class Panel { Theme, Language, History, Server, SignOut, DeleteAccount }

private val HistoryChoices = listOf(30, 90, 180, 365)

@Composable
fun SettingsScreen(onBack: () -> Unit, onAuth: (register: Boolean) -> Unit, onLicenses: () -> Unit, onSim: (subscriptionId: Int) -> Unit) {
    val services = LocalServices.current
    val context = LocalContext.current
    val links = LocalUriHandler.current
    val scope = rememberCoroutineScope()
    val settings by services.settings.settings.collectAsStateWithLifecycle()
    val account by services.remote.account.collectAsStateWithLifecycle()
    val book = simBook()
    var panel by rememberSaveable { mutableStateOf<Panel?>(null) }
    var error by remember { mutableStateOf<Int?>(null) }
    val close = { panel = null }
    fun change(edit: (AppSettings) -> AppSettings) {
        scope.launch { services.settings.update(edit) }
    }

    Column(Modifier.fillMaxSize().statusBarsPadding()) {
        BackBar(onBack)
        Column(Modifier.weight(1f).verticalScroll(rememberScrollState()).navigationBarsPadding().padding(top = 8.dp, bottom = 24.dp)) {
            ScreenTitle(stringResource(R.string.settings), Modifier.padding(start = 24.dp, end = 24.dp, bottom = 10.dp))
            SettingRow(stringResource(R.string.settings_theme), themeName(settings.theme)) { panel = Panel.Theme }
            SettingRow(stringResource(R.string.settings_language), languageName(AppLanguage.current(context))) { panel = Panel.Language }
            SettingRow(stringResource(R.string.settings_history), historyName(settings.historyDays)) { panel = Panel.History }
            if (BuildConfig.DEBUG) {
                SettingRow(stringResource(R.string.settings_server), settings.serverUrl) { panel = Panel.Server }
            }

            if (book.inPhone.isNotEmpty()) {
                SectionTitle(stringResource(R.string.sims))
                book.inPhone.forEach { line -> SimRow(line, book) { onSim(line.subscriptionId) } }
            }

            SectionTitle(stringResource(R.string.settings_account))
            when (val state = account) {
                is AccountState.SignedIn -> {
                    SettingRow(stringResource(R.string.setup_signed_in), state.email)
                    SettingRow(stringResource(R.string.sign_out)) { panel = Panel.SignOut }
                    SettingRow(stringResource(R.string.delete_account), danger = true) { panel = Panel.DeleteAccount }
                }
                AccountState.SignedOut -> {
                    Text(
                        stringResource(R.string.settings_account_none), Modifier.padding(horizontal = 24.dp, vertical = 8.dp),
                        style = MaterialTheme.typography.bodySmall, color = LintumiTheme.colors.muted,
                    )
                    SettingRow(stringResource(R.string.sign_in)) { onAuth(false) }
                    SettingRow(stringResource(R.string.create_account)) { onAuth(true) }
                }
                AccountState.Loading -> Unit
            }
            error?.let { DangerText(stringResource(it), Modifier.padding(horizontal = 24.dp, vertical = 8.dp)) }

            SectionTitle(stringResource(R.string.settings_about))
            val privacy = stringResource(R.string.privacy_policy_url)
            val terms = stringResource(R.string.terms_url)
            SettingRow(stringResource(R.string.privacy_policy)) { links.open(privacy) }
            SettingRow(stringResource(R.string.terms)) { links.open(terms) }
            SettingRow(stringResource(R.string.licenses), onClick = onLicenses)
            SettingRow(stringResource(R.string.source_code)) { links.open(BuildConfig.SOURCE_URL) }
            Text(
                stringResource(R.string.version, BuildConfig.VERSION_NAME), Modifier.padding(horizontal = 24.dp, vertical = 14.dp),
                style = MaterialTheme.typography.bodySmall, color = LintumiTheme.colors.muted,
            )
        }
    }

    when (panel) {
        null -> Unit
        Panel.Theme -> ChoiceDialog(
            stringResource(R.string.settings_theme), ThemeMode.entries, settings.theme, { themeName(it) }, close,
        ) { mode -> change { it.copy(theme = mode) } }
        Panel.Language -> ChoiceDialog(
            stringResource(R.string.settings_language), Language.entries, AppLanguage.current(context), { languageName(it) }, close,
        ) { AppLanguage.set(context, it) }
        Panel.History -> ChoiceDialog(
            stringResource(R.string.settings_history), HistoryChoices, settings.historyDays, { historyName(it) }, close,
        ) { days -> change { it.copy(historyDays = days) } }
        Panel.Server -> ServerDialog(settings.serverUrl, close) { url -> change { it.copy(serverUrl = url) } }
        Panel.SignOut -> ConfirmDialog(
            stringResource(R.string.sign_out_title), stringResource(R.string.sign_out_text), stringResource(R.string.sign_out),
            onDismiss = close,
            onConfirm = {
                close()
                scope.launch { error = runCatchingApp { services.remote.signOut() } }
            },
        )
        Panel.DeleteAccount -> DeleteAccountDialog((account as? AccountState.SignedIn)?.google == true, close)
    }
}

@Composable
private fun themeName(mode: ThemeMode) = stringResource(
    when (mode) {
        ThemeMode.System -> R.string.theme_system
        ThemeMode.Light -> R.string.theme_light
        ThemeMode.Dark -> R.string.theme_dark
    },
)

/** Languages are always written in their own language, so anyone can find theirs. */
@Composable
private fun languageName(language: Language) = when (language) {
    Language.System -> stringResource(R.string.language_system)
    Language.English -> "English"
    Language.Portuguese -> "Português (Brasil)"
}

@Composable
private fun historyName(days: Int) = pluralStringResource(R.plurals.history_days, days, days)

package com.lintumi.app.ui.setup

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Inbox
import androidx.compose.material.icons.outlined.LaptopMac
import androidx.compose.material.icons.outlined.Lock
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.lintumi.app.R
import com.lintumi.app.ui.LocalServices
import com.lintumi.app.ui.components.BackBar
import com.lintumi.app.ui.components.PageLink
import com.lintumi.app.ui.components.PrimaryButton
import com.lintumi.app.ui.components.ScreenTitle
import com.lintumi.app.ui.components.SecondaryButton
import com.lintumi.app.ui.theme.LintumiTheme

/**
 * What the app reads and sends, before it asks for anything. Google Play wants this screen: only the
 * button is a yes, and leaving is no answer. A new meaning needs a new CONSENT_VERSION.
 */
@Composable
fun ConsentScreen(onAnswer: (agreed: Boolean) -> Unit, onBack: (() -> Unit)? = null) {
    val settings by LocalServices.current.settings.settings.collectAsStateWithLifecycle()
    Column(Modifier.fillMaxSize().statusBarsPadding().navigationBarsPadding()) {
        onBack?.let { BackBar(it) }
        Column(
            Modifier.weight(1f).verticalScroll(rememberScrollState())
                .padding(start = 24.dp, end = 24.dp, top = if (onBack == null) 28.dp else 8.dp, bottom = 16.dp),
            verticalArrangement = Arrangement.spacedBy(20.dp),
        ) {
            ScreenTitle(stringResource(R.string.consent_title))
            Point(Icons.Outlined.Inbox, stringResource(R.string.consent_read_title), stringResource(R.string.consent_read_text))
            Point(
                Icons.Outlined.LaptopMac, stringResource(R.string.consent_send_title),
                stringResource(R.string.consent_send_text) + "\n\n" + stringResource(R.string.consent_history, settings.historyDays),
            )
            Point(Icons.Outlined.Lock, stringResource(R.string.consent_encrypted_title), stringResource(R.string.consent_encrypted_text))
            Text(stringResource(R.string.consent_refuse_text), style = MaterialTheme.typography.bodyMedium, color = LintumiTheme.colors.muted)
            // Lines its text up with the rest: the button has its own padding.
            PageLink(R.string.privacy_policy, R.string.privacy_policy_url, Modifier.offset(x = (-12).dp))
        }
        Column(Modifier.padding(start = 24.dp, end = 24.dp, top = 8.dp, bottom = 16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            PrimaryButton(stringResource(R.string.consent_agree), { onAnswer(true) })
            SecondaryButton(stringResource(R.string.setup_skip), { onAnswer(false) })
        }
    }
}

@Composable
private fun Point(icon: ImageVector, title: String, text: String) {
    val colors = LintumiTheme.colors
    Row(Modifier.fillMaxWidth().semantics(mergeDescendants = true) {}, horizontalArrangement = Arrangement.spacedBy(14.dp)) {
        Box(Modifier.size(40.dp).clip(CircleShape).background(colors.soft), contentAlignment = Alignment.Center) {
            Icon(icon, null, Modifier.size(20.dp), tint = colors.primary)
        }
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Text(title, style = MaterialTheme.typography.titleMedium)
            Text(text, style = MaterialTheme.typography.bodyMedium)
        }
    }
}

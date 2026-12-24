package com.lintumi.app.ui.components

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.padding
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.outlined.ArrowBackIos
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.core.view.WindowCompat
import com.lintumi.app.R
import com.lintumi.app.ui.format.findActivity
import com.lintumi.app.ui.theme.LintumiTheme

@Composable
fun BackBar(onBack: () -> Unit, modifier: Modifier = Modifier) {
    Box(modifier.padding(horizontal = 6.dp, vertical = 2.dp)) {
        RoundIconButton(Icons.AutoMirrored.Outlined.ArrowBackIos, stringResource(R.string.back), onBack, iconSize = 20.dp)
    }
}

@Composable
fun ScreenTitle(text: String, modifier: Modifier = Modifier) {
    Text(text, modifier.semantics { heading() }, style = MaterialTheme.typography.displaySmall)
}

/** Read aloud as soon as it appears. */
@Composable
fun DangerText(text: String, modifier: Modifier = Modifier) {
    Text(
        text, modifier.semantics { liveRegion = LiveRegionMode.Polite },
        color = LintumiTheme.colors.danger, style = MaterialTheme.typography.bodySmall,
    )
}

@Composable
fun ConfirmDialog(
    title: String,
    text: String,
    confirm: String,
    onConfirm: () -> Unit,
    onDismiss: () -> Unit,
    danger: Boolean = false,
    dismiss: String = stringResource(R.string.cancel),
    confirmEnabled: Boolean = true,
    extra: (@Composable () -> Unit)? = null,
) {
    val colors = LintumiTheme.colors
    AlertDialog(
        onDismissRequest = onDismiss,
        containerColor = colors.raised,
        title = { Text(title, style = MaterialTheme.typography.headlineSmall) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(16.dp)) {
                Text(text, style = MaterialTheme.typography.bodyMedium, color = colors.muted)
                extra?.invoke()
            }
        },
        confirmButton = {
            TextButton(onConfirm, enabled = confirmEnabled) {
                Text(confirm, color = if (danger) colors.danger else colors.primary, style = MaterialTheme.typography.labelLarge)
            }
        },
        dismissButton = {
            TextButton(onDismiss) { Text(dismiss, color = colors.foreground, style = MaterialTheme.typography.labelLarge) }
        },
    )
}

/** Status and navigation bar icons follow the theme picked in the app, not only the system's. */
@Composable
fun SystemBarIcons(darkStatusIcons: Boolean, darkNavigationIcons: Boolean = darkStatusIcons) {
    val view = LocalView.current
    val window = LocalContext.current.findActivity()?.window ?: return
    DisposableEffect(window, darkStatusIcons, darkNavigationIcons) {
        val bars = WindowCompat.getInsetsController(window, view)
        val before = bars.isAppearanceLightStatusBars to bars.isAppearanceLightNavigationBars
        bars.isAppearanceLightStatusBars = darkStatusIcons
        bars.isAppearanceLightNavigationBars = darkNavigationIcons
        onDispose {
            bars.isAppearanceLightStatusBars = before.first
            bars.isAppearanceLightNavigationBars = before.second
        }
    }
}

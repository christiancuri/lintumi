package com.lintumi.app.ui.components

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Check
import androidx.compose.material.icons.outlined.ContentCopy
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.minimumInteractiveComponentSize
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import com.lintumi.app.R
import com.lintumi.app.ui.format.copyText
import com.lintumi.app.ui.format.displayCode
import com.lintumi.app.ui.theme.LintumiTheme
import kotlinx.coroutines.delay

@Composable
fun PrimaryButton(
    text: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    icon: ImageVector? = null,
    enabled: Boolean = true,
    busy: Boolean = false,
) {
    val colors = LintumiTheme.colors
    BlockButton(text, onClick, modifier, colors.primary, colors.onPrimary, icon, enabled, busy)
}

@Composable
fun SecondaryButton(text: String, onClick: () -> Unit, modifier: Modifier = Modifier, enabled: Boolean = true) {
    val colors = LintumiTheme.colors
    BlockButton(text, onClick, modifier, colors.soft, colors.primary, null, enabled, false)
}

/** Drawn as Google's brand rules ask: their logo and their colors for each theme, not ours. */
@Composable
fun GoogleButton(onClick: () -> Unit, modifier: Modifier = Modifier, enabled: Boolean = true, busy: Boolean = false) {
    val dark = LintumiTheme.colors.isDark
    val border = BorderStroke(1.dp, if (dark) Color(0xFF8E918F) else Color(0xFF747775))
    BlockButton(
        stringResource(R.string.continue_with_google), onClick, modifier.border(border, BlockShape),
        if (dark) Color(0xFF131314) else Color.White, if (dark) Color(0xFFE3E3E3) else Color(0xFF1F1F1F), null, enabled, busy,
    ) { Image(painterResource(R.drawable.ic_google), null, Modifier.size(20.dp)) }
}

private val BlockShape = RoundedCornerShape(20.dp)

@Composable
private fun BlockButton(
    text: String, onClick: () -> Unit, modifier: Modifier, field: Color, ink: Color,
    icon: ImageVector?, enabled: Boolean, busy: Boolean, logo: (@Composable () -> Unit)? = null,
) {
    Row(
        modifier
            .fillMaxWidth()
            .alpha(if (enabled || busy) 1f else 0.45f)
            .clip(BlockShape)
            .background(field)
            .clickable(enabled = enabled && !busy, role = Role.Button, onClick = onClick)
            .heightIn(min = 56.dp)
            .padding(horizontal = 20.dp, vertical = 12.dp),
        horizontalArrangement = Arrangement.spacedBy(10.dp, Alignment.CenterHorizontally),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        if (busy) {
            CircularProgressIndicator(Modifier.size(20.dp), color = ink, strokeWidth = 2.dp)
        } else {
            icon?.let { Icon(it, null, Modifier.size(20.dp), tint = ink) }
            logo?.invoke()
        }
        Text(text, style = MaterialTheme.typography.titleMedium, color = ink, textAlign = TextAlign.Center)
    }
}

/** Orange copy button. It says "Copied" for a moment, since Android before 13 shows nothing. */
@Composable
fun CodeButton(code: String, modifier: Modifier = Modifier, height: Dp = 44.dp) {
    val context = LocalContext.current
    val colors = LintumiTheme.colors
    var copied by remember(code) { mutableStateOf(false) }
    if (copied) {
        LaunchedEffect(code) {
            delay(2_000)
            copied = false
        }
    }
    val label = stringResource(R.string.copy_code, displayCode(code))
    Row(
        modifier
            .minimumInteractiveComponentSize()
            .height(height)
            .clip(CircleShape)
            .background(colors.code)
            .clickable(role = Role.Button, onClickLabel = label) {
                copyText(context, code.filterNot { it == ' ' }, sensitive = true)
                copied = true
            }
            .padding(horizontal = if (height > 44.dp) 20.dp else 16.dp),
        horizontalArrangement = Arrangement.spacedBy(8.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Icon(if (copied) Icons.Outlined.Check else Icons.Outlined.ContentCopy, null, Modifier.size(17.dp), tint = colors.onCode)
        Text(
            stringResource(if (copied) R.string.copied else R.string.copy), maxLines = 1, color = colors.onCode,
            style = if (height > 44.dp) MaterialTheme.typography.labelLarge else MaterialTheme.typography.titleSmall,
        )
    }
}

/** 44 dp circle as drawn, inside a 48 dp touch target. */
@Composable
fun RoundIconButton(
    icon: ImageVector,
    label: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    size: Dp = 44.dp,
    iconSize: Dp = 22.dp,
    field: Color = Color.Transparent,
    ink: Color = LintumiTheme.colors.foreground,
    enabled: Boolean = true,
) {
    Box(
        modifier
            .minimumInteractiveComponentSize()
            .size(size)
            .alpha(if (enabled) 1f else 0.45f)
            .clip(CircleShape)
            .background(field)
            .clickable(enabled = enabled, role = Role.Button, onClick = onClick),
        contentAlignment = Alignment.Center,
    ) {
        Icon(icon, label, Modifier.size(iconSize), tint = ink)
    }
}

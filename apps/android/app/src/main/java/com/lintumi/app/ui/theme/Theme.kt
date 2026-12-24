package com.lintumi.app.ui.theme

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.material3.LocalContentColor
import androidx.compose.material3.LocalTextStyle
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.Immutable
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.graphics.Color
import com.lintumi.app.core.ThemeMode

/** Colors from the approved artboards that Material's scheme has no slot for. */
@Immutable
data class LintumiColors(
    val isDark: Boolean,
    val background: Color,
    val foreground: Color,
    val muted: Color,
    /** Fields, incoming bubbles and info cards. */
    val mist: Color,
    /** Raised parts that sit on [mist]. */
    val raised: Color,
    val border: Color,
    val primary: Color,
    val onPrimary: Color,
    val soft: Color,
    val bubbleOut: Color,
    val onBubbleOut: Color,
    /** Orange always means a code. */
    val codeField: Color,
    val codeLabel: Color,
    val danger: Color,
) {
    val code = Color(0xFFFF8A3D)
    val onCode = Color(0xFF2A1200)
}

val BrandTeal = Color(0xFF0B7A75)

private val Light = LintumiColors(
    isDark = false,
    background = Color(0xFFF5F8F7),
    foreground = Color(0xFF0B1614),
    muted = Color(0xFF52625F),
    mist = Color(0xFFE9F0EE),
    raised = Color(0xFFFFFFFF),
    border = Color(0xFFD9E3E0),
    primary = BrandTeal,
    onPrimary = Color(0xFFFFFFFF),
    soft = Color(0xFFD8EEEB),
    bubbleOut = BrandTeal,
    onBubbleOut = Color(0xFFFFFFFF),
    codeField = Color(0xFFFFEBDB),
    codeLabel = Color(0xFF9A3D00),
    danger = Color(0xFFB3261E),
)

private val Dark = LintumiColors(
    isDark = true,
    background = Color(0xFF08100F),
    foreground = Color(0xFFEAF2F0),
    muted = Color(0xFF93A5A1),
    mist = Color(0xFF182523),
    raised = Color(0xFF101A19),
    border = Color(0xFF263532),
    primary = Color(0xFF45C9BD),
    onPrimary = Color(0xFF04211E),
    soft = Color(0xFF12322F),
    bubbleOut = Color(0xFF0F6B66),
    onBubbleOut = Color(0xFFFFFFFF),
    codeField = Color(0xFF33200F),
    codeLabel = Color(0xFFFFB27A),
    danger = Color(0xFFFFB4AB),
)

private fun scheme(c: LintumiColors) = (if (c.isDark) darkColorScheme() else lightColorScheme()).copy(
    primary = c.primary, onPrimary = c.onPrimary,
    primaryContainer = c.soft, onPrimaryContainer = c.primary,
    secondary = c.muted, onSecondary = c.background,
    secondaryContainer = c.soft, onSecondaryContainer = c.primary,
    background = c.background, onBackground = c.foreground,
    surface = c.background, onSurface = c.foreground,
    surfaceVariant = c.mist, onSurfaceVariant = c.muted,
    surfaceContainerLowest = c.raised, surfaceContainerLow = c.raised, surfaceContainer = c.raised,
    surfaceContainerHigh = c.raised, surfaceContainerHighest = c.mist,
    outline = c.muted, outlineVariant = c.border,
    error = c.danger, onError = c.background,
    inverseSurface = c.foreground, inverseOnSurface = c.background,
)

private val LocalColors = staticCompositionLocalOf { Light }

object LintumiTheme {
    val colors: LintumiColors @Composable get() = LocalColors.current
}

@Composable
fun ThemeMode.isDark(): Boolean = when (this) {
    ThemeMode.System -> isSystemInDarkTheme()
    ThemeMode.Light -> false
    ThemeMode.Dark -> true
}

@Composable
fun LintumiTheme(mode: ThemeMode = ThemeMode.System, content: @Composable () -> Unit) {
    val colors = if (mode.isDark()) Dark else Light
    MaterialTheme(colorScheme = scheme(colors), typography = LintumiTypography) {
        // Screens draw on a plain background, without Surface, so the defaults are set here.
        CompositionLocalProvider(
            LocalColors provides colors,
            LocalContentColor provides colors.foreground,
            LocalTextStyle provides LintumiTypography.bodyMedium,
            content = content,
        )
    }
}

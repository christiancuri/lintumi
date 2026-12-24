package com.lintumi.app.ui.theme

import androidx.compose.material3.Typography
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.em
import androidx.compose.ui.unit.sp
import com.lintumi.app.R

val Geist = FontFamily(
    Font(R.font.geist_regular, FontWeight.Normal),
    Font(R.font.geist_medium, FontWeight.Medium),
    Font(R.font.geist_semibold, FontWeight.SemiBold),
)
val GeistMono = FontFamily(Font(R.font.geist_mono_regular, FontWeight.Normal))
val InstrumentSerif = FontFamily(Font(R.font.instrument_serif_regular, FontWeight.Normal))

private fun geist(size: Int, line: Double, weight: FontWeight = FontWeight.Normal) =
    TextStyle(fontFamily = Geist, fontWeight = weight, fontSize = size.sp, lineHeight = line.sp)

private fun serif(size: Int) = TextStyle(
    fontFamily = InstrumentSerif, fontWeight = FontWeight.Normal,
    fontSize = size.sp, lineHeight = (size + 2).sp, letterSpacing = (-0.02).em,
)

internal val LintumiTypography = Typography(
    displayLarge = serif(46), displayMedium = serif(46), displaySmall = serif(42),
    headlineLarge = serif(32), headlineMedium = serif(28), headlineSmall = geist(20, 26.0, FontWeight.SemiBold),
    titleLarge = geist(17, 22.0, FontWeight.SemiBold),
    titleMedium = geist(16, 22.4, FontWeight.SemiBold),
    titleSmall = geist(14, 19.6, FontWeight.SemiBold),
    bodyLarge = geist(16, 22.4),
    bodyMedium = geist(15, 21.3),
    bodySmall = geist(14, 19.6),
    labelLarge = geist(15, 21.0, FontWeight.SemiBold),
    labelMedium = geist(14, 19.6, FontWeight.Medium),
    labelSmall = geist(12, 16.8),
)

/** 13 sp: times, numbers under a name, day separators. */
val Typography.meta: TextStyle get() = MetaStyle
private val MetaStyle = geist(13, 18.2)

fun codeStyle(size: Int) =
    TextStyle(fontFamily = GeistMono, fontWeight = FontWeight.SemiBold, fontSize = size.sp, lineHeight = (size * 1.25).sp)

package com.lintumi.app.ui.components

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.size
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.SimCard
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.lintumi.app.core.SimBook
import com.lintumi.app.core.SimColor
import com.lintumi.app.core.SimLine
import com.lintumi.app.ui.LocalServices
import com.lintumi.app.ui.theme.LintumiTheme
import com.lintumi.app.ui.theme.meta

@Composable
fun simBook(): SimBook {
    val book by LocalServices.current.sims.book.collectAsStateWithLifecycle()
    return book
}

/** The same shades in every client. */
@Composable
fun SimColor.shade(): Color {
    val dark = LintumiTheme.colors.isDark
    return when (this) {
        SimColor.Blue -> if (dark) Color(0xFF7FA8F5) else Color(0xFF2F6FDE)
        SimColor.Violet -> if (dark) Color(0xFFB39AF0) else Color(0xFF7A4FD0)
        SimColor.Pink -> if (dark) Color(0xFFF08DB8) else Color(0xFFC23B7A)
        SimColor.Green -> if (dark) Color(0xFF8CC587) else Color(0xFF3F7D3A)
        SimColor.Gray -> if (dark) Color(0xFFA3AEB8) else Color(0xFF5F6B76)
    }
}

/** Without its name beside it, the glyph needs a [label]. */
@Composable
fun SimGlyph(line: SimLine, label: String? = null, size: Dp = 16.dp) {
    Icon(Icons.Outlined.SimCard, label, Modifier.size(size), tint = line.color.shade())
}

/** Glyph and [text]. The color is only on the glyph. */
@Composable
fun SimTag(
    line: SimLine, text: String, modifier: Modifier = Modifier,
    style: TextStyle = MaterialTheme.typography.meta, color: Color = LintumiTheme.colors.muted,
) {
    Row(modifier, horizontalArrangement = Arrangement.spacedBy(4.dp), verticalAlignment = Alignment.CenterVertically) {
        SimGlyph(line, size = 14.dp)
        Text(text, style = style, color = color, maxLines = 1, overflow = TextOverflow.Ellipsis)
    }
}

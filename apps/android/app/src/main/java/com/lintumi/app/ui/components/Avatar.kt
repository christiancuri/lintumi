package com.lintumi.app.ui.components

import android.net.Uri
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Group
import androidx.compose.material.icons.outlined.Person
import androidx.compose.material.icons.outlined.Tag
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import com.lintumi.app.ui.theme.LintumiTheme

enum class AvatarTone(internal val light: Pair<Long, Long>, internal val dark: Pair<Long, Long>) {
    Pink(0xFFF6DDE8 to 0xFF83264F, 0xFF4B2036 to 0xFFFFC4DC),
    Blue(0xFFDDE6FB to 0xFF23438F, 0xFF1E2F5C to 0xFFC2D2FF),
    Olive(0xFFE6E9C9 to 0xFF4C5210, 0xFF363B14 to 0xFFDDE4A0),
    Teal(0xFFD8EEEB to 0xFF0A5450, 0xFF12403C to 0xFFA6E8E1),
    Grey(0xFFE2E8E6 to 0xFF3D4B48, 0xFF263532 to 0xFFC3D0CD),
    Code(0xFFFFE3CC to 0xFF7A3100, 0xFF4A2A12 to 0xFFFFCDA6),
}

private val PeopleTones = listOf(AvatarTone.Pink, AvatarTone.Blue, AvatarTone.Olive, AvatarTone.Teal)

/** Color is for people; companies and unknown numbers stay grey, a fresh code is orange. */
fun avatarTone(title: String, person: Boolean, freshCode: Boolean): AvatarTone = when {
    freshCode -> AvatarTone.Code
    !person || initialsOf(title) == null -> AvatarTone.Grey
    else -> PeopleTones[title.hashCode().mod(PeopleTones.size)]
}

/** Null when there is no name to take letters from, as in a plain number. */
fun initialsOf(title: String): String? {
    val words = title.split(' ', '-', '.').mapNotNull { word -> word.filter { it.isLetter() }.ifEmpty { null } }
    val letters = when (words.size) {
        0 -> return null
        1 -> words[0].take(2)
        else -> "${words.first().first()}${words.last().first()}"
    }
    return letters.uppercase()
}

@Composable
fun Avatar(
    title: String,
    modifier: Modifier = Modifier,
    size: Dp = 48.dp,
    photo: Uri? = null,
    person: Boolean = true,
    group: Boolean = false,
    /** Shows the number sign used for senders of codes. */
    codeSender: Boolean = false,
    freshCode: Boolean = false,
) {
    val tone = avatarTone(title, person, freshCode)
    val (field, ink) = if (LintumiTheme.colors.isDark) tone.dark else tone.light
    val image = photo?.let { rememberUriImage(it, size) }
    // The name is always next to the picture, so screen readers skip this.
    Box(
        modifier.size(size).clip(CircleShape).background(Color(field)).clearAndSetSemantics {},
        contentAlignment = Alignment.Center,
    ) {
        val icon = size * 0.46f
        val initials = initialsOf(title)
        when {
            image != null -> Image(image, null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
            group -> Icon(Icons.Outlined.Group, null, Modifier.size(icon), tint = Color(ink))
            codeSender -> Icon(Icons.Outlined.Tag, null, Modifier.size(icon), tint = Color(ink))
            initials != null -> Text(
                initials, color = Color(ink), fontWeight = FontWeight.SemiBold, maxLines = 1,
                // Tied to the circle, not to the user's font size, or large text would not fit.
                fontSize = with(LocalDensity.current) { (size / 3).toSp() },
            )
            else -> Icon(Icons.Outlined.Person, null, Modifier.size(icon), tint = Color(ink))
        }
    }
}

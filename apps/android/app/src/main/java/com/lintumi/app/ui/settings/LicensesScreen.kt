package com.lintumi.app.ui.settings

import androidx.annotation.RawRes
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalResources
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.unit.dp
import com.lintumi.app.R
import com.lintumi.app.ui.components.BackBar
import com.lintumi.app.ui.components.ScreenTitle
import com.lintumi.app.ui.theme.Geist
import com.lintumi.app.ui.theme.LintumiTheme

private class License(val name: String, val license: String, val url: String? = null, @param:RawRes val text: Int? = null)

private const val APACHE = "Apache License 2.0"
private const val OFL = "SIL Open Font License 1.1"

private val Licenses = listOf(
    License("lintumi", "GNU AGPL 3.0", "https://www.gnu.org/licenses/agpl-3.0.html"),
    License("Geist, Geist Mono", OFL, text = R.raw.license_geist),
    License("Instrument Serif", OFL, text = R.raw.license_instrument_serif),
    License("AndroidX, Jetpack Compose, Material Icons", APACHE, "https://www.apache.org/licenses/LICENSE-2.0"),
    License("Kotlin, kotlinx.coroutines, kotlinx.serialization", APACHE, "https://www.apache.org/licenses/LICENSE-2.0"),
    License("OkHttp, Okio", APACHE, "https://www.apache.org/licenses/LICENSE-2.0"),
    License("Firebase Cloud Messaging", APACHE, "https://www.apache.org/licenses/LICENSE-2.0"),
    License("Google Play services, Google Identity", "Android SDK License", "https://developer.android.com/studio/terms.html"),
    License("ZXing, ZXing Android Embedded", APACHE, "https://www.apache.org/licenses/LICENSE-2.0"),
)

@Composable
fun LicensesScreen(onBack: () -> Unit) {
    val resources = LocalResources.current
    val links = LocalUriHandler.current
    var open by rememberSaveable { mutableStateOf<Int?>(null) }
    Column(Modifier.fillMaxSize().statusBarsPadding()) {
        BackBar(onBack)
        Column(Modifier.weight(1f).verticalScroll(rememberScrollState()).navigationBarsPadding().padding(top = 8.dp, bottom = 24.dp)) {
            ScreenTitle(stringResource(R.string.licenses), Modifier.padding(start = 24.dp, end = 24.dp, bottom = 10.dp))
            Licenses.forEachIndexed { index, item ->
                SettingRow(item.name, item.license) {
                    if (item.url != null) runCatching { links.openUri(item.url) } else open = if (open == index) null else index
                }
                if (open == index && item.text != null) {
                    // The font files must travel with the full text of their license.
                    val text = remember(index) { resources.openRawResource(item.text).bufferedReader().use { it.readText() } }
                    Text(
                        text, Modifier.padding(horizontal = 24.dp, vertical = 8.dp),
                        style = MaterialTheme.typography.labelSmall, color = LintumiTheme.colors.muted,
                    )
                }
            }
        }
    }
}

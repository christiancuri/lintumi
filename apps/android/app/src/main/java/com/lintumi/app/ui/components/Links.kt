package com.lintumi.app.ui.components

import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.platform.UriHandler
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.lintumi.app.R
import com.lintumi.app.ui.theme.LintumiTheme

/** A phone without a browser has nowhere to open a page. */
fun UriHandler.open(url: String) { runCatching { openUri(url) } }

@Composable
fun LegalLinks(modifier: Modifier = Modifier) {
    FlowRow(modifier.fillMaxWidth(), horizontalArrangement = Arrangement.Center) {
        PageLink(R.string.privacy_policy, R.string.privacy_policy_url)
        PageLink(R.string.terms, R.string.terms_url)
    }
}

/** The address is a string too, so the page opens in the language of the app. */
@Composable
fun PageLink(@StringRes text: Int, @StringRes url: Int, modifier: Modifier = Modifier) {
    val links = LocalUriHandler.current
    val address = stringResource(url)
    TextButton({ links.open(address) }, modifier.heightIn(min = 48.dp)) {
        Text(stringResource(text), style = MaterialTheme.typography.labelMedium, color = LintumiTheme.colors.primary)
    }
}

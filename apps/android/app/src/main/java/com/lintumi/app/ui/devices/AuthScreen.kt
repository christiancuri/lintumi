package com.lintumi.app.ui.devices

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.autofill.ContentType
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.contentType
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import com.lintumi.app.R
import com.lintumi.app.ui.LocalServices
import com.lintumi.app.ui.components.BackBar
import com.lintumi.app.ui.components.DangerText
import com.lintumi.app.ui.components.FormField
import com.lintumi.app.ui.components.GoogleButton
import com.lintumi.app.ui.components.LegalLinks
import com.lintumi.app.ui.components.PasswordField
import com.lintumi.app.ui.components.PrimaryButton
import com.lintumi.app.ui.components.ScreenTitle
import com.lintumi.app.ui.googleIdToken
import com.lintumi.app.ui.hasGoogleSignIn
import com.lintumi.app.ui.runCatchingApp
import com.lintumi.app.ui.theme.LintumiTheme
import kotlinx.coroutines.launch

private enum class Way { Password, Google }

@Composable
fun AuthScreen(register: Boolean, onBack: () -> Unit, onSignedIn: () -> Unit) {
    val remote = LocalServices.current.remote
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    var creating by rememberSaveable { mutableStateOf(register) }
    var email by rememberSaveable { mutableStateOf("") }
    // Not saveable: a password must not be written to disk with the screen's state.
    var password by remember { mutableStateOf("") }
    var busy by remember { mutableStateOf<Way?>(null) }
    var error by remember { mutableStateOf<Int?>(null) }
    val ready = busy == null && '@' in email && if (creating) password.length >= 8 else password.isNotEmpty()

    /** [signIn] returns false when the user gave up. */
    fun run(way: Way, signIn: suspend () -> Boolean) {
        if (busy != null) return
        busy = way
        error = null
        scope.launch {
            try {
                var done = false
                error = runCatchingApp { done = signIn() }
                if (done) onSignedIn()
            } finally {
                busy = null
            }
        }
    }

    fun submit() {
        if (!ready) return
        run(Way.Password) {
            if (creating) remote.register(email, password) else remote.login(email, password)
            true
        }
    }

    fun google() = run(Way.Google) {
        val token = googleIdToken(context)
        token?.let { remote.continueWithGoogle(it) }
        token != null
    }

    Column(Modifier.fillMaxSize().statusBarsPadding().navigationBarsPadding().imePadding()) {
        BackBar(onBack)
        Column(
            Modifier.weight(1f).verticalScroll(rememberScrollState()).padding(start = 24.dp, end = 24.dp, top = 8.dp, bottom = 16.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp),
        ) {
            ScreenTitle(stringResource(if (creating) R.string.create_account_title else R.string.sign_in), Modifier.padding(bottom = 12.dp))
            FormField(
                email, { email = it.trim() }, stringResource(R.string.email),
                Modifier.semantics { contentType = ContentType.Username + ContentType.EmailAddress },
                KeyboardOptions(keyboardType = KeyboardType.Email, imeAction = ImeAction.Next),
            )
            PasswordField(password, { password = it }, new = creating, onDone = ::submit)
            error?.let { DangerText(stringResource(it)) }
            PrimaryButton(
                stringResource(if (creating) R.string.create_account else R.string.sign_in), ::submit,
                Modifier.padding(top = 8.dp), enabled = ready, busy = busy == Way.Password,
            )
            if (hasGoogleSignIn) GoogleButton(::google, enabled = busy == null, busy = busy == Way.Google)
            TextButton({ creating = !creating; error = null }, Modifier.fillMaxWidth().heightIn(min = 48.dp), enabled = busy == null) {
                Text(
                    stringResource(if (creating) R.string.have_account else R.string.no_account),
                    style = MaterialTheme.typography.labelLarge, color = LintumiTheme.colors.primary,
                )
            }
            LegalLinks()
        }
    }
}

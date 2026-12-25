package com.lintumi.app

import android.content.Context
import android.content.res.Configuration
import android.os.Bundle
import android.os.LocaleList
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import com.lintumi.app.core.Consent
import com.lintumi.app.core.ThemeMode
import com.lintumi.app.preview.FakeServices
import com.lintumi.app.ui.ComposeRequest
import com.lintumi.app.ui.DraftStore
import com.lintumi.app.ui.LintumiProviders
import com.lintumi.app.ui.LintumiRoot
import com.lintumi.app.ui.LocalPhoneSetup
import com.lintumi.app.ui.devices.AuthScreen
import com.lintumi.app.ui.devices.DevicesScreen
import com.lintumi.app.ui.settings.LicensesScreen
import com.lintumi.app.ui.settings.SettingsScreen
import com.lintumi.app.ui.settings.SimScreen
import com.lintumi.app.ui.setup.PhoneSetup
import com.lintumi.app.ui.setup.SetupStep

/**
 * The whole UI over invented data, for screenshots. Nothing here reads or sends a real text.
 *
 * Extras: screen = inbox (default), consent, setup, notdefault, chat, code, group, failed, download, new, devices, auth, settings, sim, licenses;
 * theme = system, light, dark; lang = en, pt-BR; signedIn = true (default) or false; consented = true (default) or false, as after "Not now";
 * sims = two (default), one, gone (the first line was taken out).
 */
class PreviewActivity : ComponentActivity() {
    override fun attachBaseContext(newBase: Context) {
        val tag = language ?: return super.attachBaseContext(newBase)
        val configuration = Configuration(newBase.resources.configuration)
        configuration.setLocales(LocaleList.forLanguageTags(tag))
        super.attachBaseContext(newBase.createConfigurationContext(configuration))
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        enableEdgeToEdge()
        super.onCreate(savedInstanceState)
        val wanted = intent.getStringExtra("lang")
        if (wanted != language) {
            // The context is made before the intent is known, so the activity starts once more.
            language = wanted
            recreate()
            return
        }
        val screen = intent.getStringExtra("screen") ?: "inbox"
        val theme = when (intent.getStringExtra("theme")) {
            "light" -> ThemeMode.Light
            "dark" -> ThemeMode.Dark
            else -> ThemeMode.System
        }
        val services = FakeServices(
            this, resources.configuration.locales[0].language == "pt", theme,
            signedIn = intent.getBooleanExtra("signedIn", true), setupDone = screen != "setup" && screen != "consent",
            consent = if (screen == "consent") Consent() else Consent.answer(intent.getBooleanExtra("consented", true)),
            sims = intent.getStringExtra("sims") ?: "two",
        )
        val drafts = DraftStore(this, "preview-drafts")
        val phone = FakePhone(ready = screen !in setOf("consent", "setup", "notdefault"))
        setContent {
            CompositionLocalProvider(LocalPhoneSetup provides phone) {
                when (screen) {
                    "devices" -> LintumiProviders(services, drafts) { DevicesScreen(::finish, {}, {}) }
                    "auth" -> LintumiProviders(services, drafts) { AuthScreen(true, ::finish, ::finish) }
                    "settings" -> LintumiProviders(services, drafts) { SettingsScreen(::finish, {}, {}, {}) }
                    "sim" -> LintumiProviders(services, drafts) { SimScreen(1, ::finish) }
                    "licenses" -> LintumiProviders(services, drafts) { LicensesScreen(::finish) }
                    else -> Root(services, drafts, screen)
                }
            }
        }
    }

    @Composable
    private fun Root(services: FakeServices, drafts: DraftStore, screen: String) {
        var thread by remember { mutableStateOf(Threads[screen]) }
        var compose by remember { mutableStateOf(if (screen == "new") ComposeRequest(emptyList(), "") else null) }
        LintumiRoot(services, thread, compose, drafts) {
            thread = null
            compose = null
        }
    }

    private companion object {
        var language: String? = null
        val Threads = mapOf("chat" to 1L, "code" to 2L, "group" to 9L, "failed" to 10L, "download" to 11L)
    }
}

/** On the setup screen only the first step is open, so it looks like a new install. */
private class FakePhone(private val ready: Boolean) : PhoneSetup {
    override fun isDefaultSms(context: Context) = ready
    override fun missing(context: Context, step: SetupStep) = emptyArray<String>()
}

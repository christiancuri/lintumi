package com.lintumi.app

import android.content.Context
import android.content.Intent
import android.os.Bundle
import android.view.View
import android.view.ViewTreeObserver
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.lifecycle.lifecycleScope
import com.lintumi.app.sms.Notifications
import com.lintumi.app.sync.Background
import com.lintumi.app.ui.ComposeRequest
import com.lintumi.app.ui.LintumiRoot
import com.lintumi.app.ui.settings.AppLanguage
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.launch
import kotlinx.coroutines.withTimeoutOrNull

class MainActivity : ComponentActivity() {
    private var openThread by mutableStateOf<Long?>(null)
    private var compose by mutableStateOf<ComposeRequest?>(null)

    override fun attachBaseContext(base: Context) = super.attachBaseContext(AppLanguage.wrap(base))

    override fun onCreate(savedInstanceState: Bundle?) {
        enableEdgeToEdge()
        super.onCreate(savedInstanceState)
        if (savedInstanceState == null) read(intent)
        setContent { LintumiRoot(container, openThread, compose) { openThread = null; compose = null } }
        if (container.settings.settings.value.setupDone) holdFirstFrame()
    }

    /** Keeps the system's launch screen until there is a list to show, so the app never opens on an empty one. */
    private fun holdFirstFrame() {
        val conversations = container.messages.conversations
        if (conversations.value != null) return
        // Starts reading now, before the inbox is composed.
        val waiting = lifecycleScope.launch { withTimeoutOrNull(HOLD_MS) { conversations.first { it != null } } }
        val content = findViewById<View>(android.R.id.content)
        content.viewTreeObserver.addOnPreDrawListener(object : ViewTreeObserver.OnPreDrawListener {
            override fun onPreDraw(): Boolean {
                if (waiting.isActive) return false
                content.viewTreeObserver.removeOnPreDrawListener(this)
                return true
            }
        })
        // Without this nothing asks for a frame when the wait ends.
        waiting.invokeOnCompletion { content.postInvalidateOnAnimation() }
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        read(intent)
    }

    override fun onResume() {
        super.onResume()
        // A permission or the SMS role may have just been granted in the system settings.
        container.messages.nudge()
        container.scope.launch { container.refreshSims() }
        if (container.remote.signedIn) Background.update(this)
    }

    private fun read(intent: Intent) {
        val data = intent.data ?: return
        if (intent.action == Notifications.OPEN) {
            openThread = data.host?.toLongOrNull()
        } else if (data.scheme in setOf("sms", "smsto", "mms", "mmsto")) {
            val parts = data.schemeSpecificPart.split('?', limit = 2)
            val to = parts[0].split(',', ';').map(String::trim).filter(String::isNotEmpty)
            val body = intent.getStringExtra("sms_body") ?: intent.getStringExtra(Intent.EXTRA_TEXT)
                ?: parts.getOrNull(1)?.split('&')?.firstOrNull { it.startsWith("body=") }?.removePrefix("body=")
            compose = ComposeRequest(to, body.orEmpty())
        }
    }

    private companion object {
        /** A phone with a slow message store opens without its list rather than looking stuck. */
        const val HOLD_MS = 1_500L
    }
}

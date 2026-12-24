package com.lintumi.app

import android.content.Context
import android.content.Intent
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.lintumi.app.sms.Notifications
import com.lintumi.app.sync.ConnectionService
import com.lintumi.app.ui.ComposeRequest
import com.lintumi.app.ui.LintumiRoot
import com.lintumi.app.ui.settings.AppLanguage

class MainActivity : ComponentActivity() {
    private var openThread by mutableStateOf<Long?>(null)
    private var compose by mutableStateOf<ComposeRequest?>(null)

    override fun attachBaseContext(base: Context) = super.attachBaseContext(AppLanguage.wrap(base))

    override fun onCreate(savedInstanceState: Bundle?) {
        enableEdgeToEdge()
        super.onCreate(savedInstanceState)
        if (savedInstanceState == null) read(intent)
        setContent { LintumiRoot(container, openThread, compose) { openThread = null; compose = null } }
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        read(intent)
    }

    override fun onResume() {
        super.onResume()
        // A permission or the SMS role may have just been granted in the system settings.
        container.messages.nudge()
        if (container.remote.signedIn) ConnectionService.update(this)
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
}

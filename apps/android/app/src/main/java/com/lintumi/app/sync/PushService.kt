package com.lintumi.app.sync

import android.content.Context
import android.util.Log
import androidx.core.content.edit
import com.google.android.gms.common.ConnectionResult
import com.google.android.gms.common.GoogleApiAvailabilityLight
import com.google.android.gms.tasks.Task
import com.google.firebase.FirebaseApp
import com.google.firebase.FirebaseOptions
import com.google.firebase.messaging.FirebaseMessaging
import com.google.firebase.messaging.FirebaseMessagingService
import com.google.firebase.messaging.RemoteMessage
import com.lintumi.app.BuildConfig
import com.lintumi.app.container
import com.lintumi.app.core.AppException
import kotlinx.coroutines.launch
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlinx.coroutines.withTimeoutOrNull
import kotlin.coroutines.resume
import kotlin.coroutines.resumeWithException

/**
 * Firebase Cloud Messaging, started by hand. The server sends to registration tokens, so these calls stay until it
 * sends to Firebase installation ids.
 */
@Suppress("DEPRECATION")
class FirebaseTokens(private val context: Context) : TokenSource {
    override val available: Boolean
        get() = BuildConfig.FIREBASE_APP_ID.isNotEmpty() &&
            GoogleApiAvailabilityLight.getInstance().isGooglePlayServicesAvailable(context) == ConnectionResult.SUCCESS

    /** Needed in every process that gets messages. */
    fun start() {
        if (BuildConfig.FIREBASE_APP_ID.isEmpty() || FirebaseApp.getApps(context).isNotEmpty()) return
        val options = FirebaseOptions.Builder()
            .setProjectId(BuildConfig.FIREBASE_PROJECT_ID)
            .setGcmSenderId(BuildConfig.FIREBASE_SENDER_ID)
            .setApplicationId(BuildConfig.FIREBASE_APP_ID)
            .setApiKey(BuildConfig.FIREBASE_API_KEY)
            .build()
        FirebaseApp.initializeApp(context, options)
    }

    private fun messaging(): FirebaseMessaging {
        start()
        return FirebaseMessaging.getInstance()
    }

    override suspend fun token(): String = messaging().run {
        // From here on Firebase renews the token by itself.
        isAutoInitEnabled = true
        token.await()
    }

    override suspend fun delete() {
        messaging().run {
            isAutoInitEnabled = false
            deleteToken().await()
        }
    }

    private suspend fun <T> Task<T>.await(): T = withTimeoutOrNull(WAIT_MS) {
        suspendCancellableCoroutine { waiting ->
            addOnCompleteListener(Runnable::run) { task ->
                if (!waiting.isActive) return@addOnCompleteListener
                if (task.isSuccessful) waiting.resume(Result.success(task.result))
                else waiting.resumeWithException(task.exception ?: AppException("push_failed"))
            }
        }
    }?.getOrThrow() ?: throw AppException("push_timeout")

    private companion object { const val WAIT_MS = 15_000L }
}

/** The server says "wake up" and nothing else: a linked device wants something. */
class PushService : FirebaseMessagingService() {
    override fun onMessageReceived(message: RemoteMessage) {
        log(message)
        if (!container.remote.gate.open) return
        // First, so it goes on if this process is stopped. It also uploads what the commands changed.
        SyncWorker.wake(this)
        // The commands do not wait for a job to start. Firebase gives 20 seconds, and less on a busy phone.
        val commands = container.scope.launch { quietly { container.remote.commandsNow() } }
        runBlocking { withTimeoutOrNull(HANDLE_MS) { commands.join() } }
    }

    /** Google gave up on some messages, so look at once. */
    override fun onDeletedMessages() {
        if (container.remote.gate.open) SyncWorker.wake(this)
    }

    @Deprecated("See FirebaseTokens")
    override fun onNewToken(token: String) {
        container.scope.launch { quietly { container.push.settle() } }
    }

    /** Android lowers the priority of apps whose messages show no notification. The counts tell whether it does. */
    private fun log(message: RemoteMessage) {
        val counts = getSharedPreferences("push", MODE_PRIVATE)
        val lowered = message.priority != message.originalPriority
        val all = counts.getInt(ALL, 0) + 1
        val low = counts.getInt(LOWERED, 0) + if (lowered) 1 else 0
        counts.edit { putInt(ALL, all); putInt(LOWERED, low) }
        val delay = System.currentTimeMillis() - message.sentTime
        Log.i("lintumi", "Wake $all ($low lowered): priority ${message.priority} of ${message.originalPriority}, after $delay ms")
    }

    private companion object {
        const val HANDLE_MS = 8_000L
        const val ALL = "received"
        const val LOWERED = "lowered"
    }
}

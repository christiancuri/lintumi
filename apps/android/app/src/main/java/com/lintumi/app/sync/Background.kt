package com.lintumi.app.sync

import android.app.Service
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.os.Build
import android.os.IBinder
import android.util.Log
import androidx.core.app.ServiceCompat
import androidx.work.Constraints
import androidx.work.CoroutineWorker
import androidx.work.ExistingPeriodicWorkPolicy
import androidx.work.ExistingWorkPolicy
import androidx.work.NetworkType
import androidx.work.OneTimeWorkRequestBuilder
import androidx.work.PeriodicWorkRequestBuilder
import androidx.work.WorkManager
import androidx.work.WorkerParameters
import com.lintumi.app.container
import com.lintumi.app.sms.async
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.runInterruptible
import java.util.concurrent.TimeUnit

/** Keeps the event stream open so a text typed on another device leaves within a second. */
class ConnectionService : Service() {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Default)
    private var started = false

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        val type = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE) ServiceInfo.FOREGROUND_SERVICE_TYPE_REMOTE_MESSAGING else 0
        ServiceCompat.startForeground(this, NOTIFICATION, container.notifications.connection(), type)
        if (!container.remote.signedIn) {
            stopSelf()
            return START_NOT_STICKY
        }
        if (!started) {
            started = true
            scope.launch { stream() }
            scope.launch { container.messages.changes.collect { quietly { container.remote.syncNow() } } }
        }
        return START_STICKY
    }

    private suspend fun stream() {
        var wait = 1_000L
        while (scope.isActive && container.remote.signedIn) {
            quietly {
                runInterruptible(Dispatchers.IO) {
                    container.api.listen(
                        onOpen = { wait = 1_000L; container.remote.trigger() },
                        onEvent = { event -> if (event == "change") scope.launch { quietly { container.remote.commandsNow() } } },
                    )
                }
            }
            delay(wait)
            wait = (wait * 2).coerceAtMost(60_000L)
        }
        stopSelf()
    }

    override fun onDestroy() = scope.cancel()

    companion object {
        private const val NOTIFICATION = 1

        fun update(context: Context) {
            val intent = Intent(context, ConnectionService::class.java)
            if (!context.container.remote.signedIn) {
                context.stopService(intent)
                WorkManager.getInstance(context).cancelUniqueWork(SyncWorker.PERIODIC)
                return
            }
            SyncWorker.schedule(context)
            // Android refuses this from the background; the periodic job still syncs then.
            runCatching { context.startForegroundService(intent) }.onFailure { Log.w("lintumi", "Service: ${it.javaClass.simpleName}") }
        }
    }
}

class SyncWorker(context: Context, params: WorkerParameters) : CoroutineWorker(context, params) {
    override suspend fun doWork(): Result {
        val container = applicationContext.container
        container.recover()
        return if (quietly { container.remote.syncNow() }) Result.success() else Result.retry()
    }

    companion object {
        const val PERIODIC = "sync"
        private val online = Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build()

        fun schedule(context: Context) {
            val work = PeriodicWorkRequestBuilder<SyncWorker>(15, TimeUnit.MINUTES).setConstraints(online).build()
            WorkManager.getInstance(context).enqueueUniquePeriodicWork(PERIODIC, ExistingPeriodicWorkPolicy.KEEP, work)
        }

        fun once(context: Context) {
            val work = OneTimeWorkRequestBuilder<SyncWorker>().setConstraints(online).build()
            WorkManager.getInstance(context).enqueueUniqueWork("sync-now", ExistingWorkPolicy.REPLACE, work)
        }
    }
}

class BootReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) = async(context) {
        if (it.remote.signedIn) ConnectionService.update(context.applicationContext)
    }
}

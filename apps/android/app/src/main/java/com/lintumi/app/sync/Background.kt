package com.lintumi.app.sync

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.os.Build
import androidx.work.Constraints
import androidx.work.CoroutineWorker
import androidx.work.ExistingPeriodicWorkPolicy
import androidx.work.ExistingWorkPolicy
import androidx.work.NetworkType
import androidx.work.OneTimeWorkRequestBuilder
import androidx.work.OutOfQuotaPolicy
import androidx.work.PeriodicWorkRequestBuilder
import androidx.work.WorkManager
import androidx.work.WorkerParameters
import com.lintumi.app.container
import com.lintumi.app.sms.async
import kotlinx.coroutines.launch
import java.util.concurrent.TimeUnit

/** What reaches the phone while the app is closed: the periodic job, and wake-ups from the server. The gate decides. */
object Background {
    fun update(context: Context) {
        val container = context.container
        if (container.remote.gate.pending) SyncWorker.schedule(context) else SyncWorker.cancel(context)
        container.scope.launch { quietly { container.push.settle() } }
    }
}

class SyncWorker(context: Context, params: WorkerParameters) : CoroutineWorker(context, params) {
    override suspend fun doWork(): Result {
        val container = applicationContext.container
        container.recover()
        return if (quietly { container.remote.syncNow() }) Result.success() else Result.retry()
    }

    companion object {
        private const val PERIODIC = "sync"
        private val online = Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build()

        fun schedule(context: Context) {
            val work = PeriodicWorkRequestBuilder<SyncWorker>(15, TimeUnit.MINUTES).setConstraints(online).build()
            WorkManager.getInstance(context).enqueueUniquePeriodicWork(PERIODIC, ExistingPeriodicWorkPolicy.KEEP, work)
        }

        fun cancel(context: Context) { WorkManager.getInstance(context).cancelUniqueWork(PERIODIC) }

        /** After a change on this phone. */
        fun once(context: Context) = soon(context, "sync-now")

        /** Apart from [once], so a new text does not stop the work of a wake-up. */
        fun wake(context: Context) = soon(context, "wake")

        private fun soon(context: Context, name: String) {
            val work = OneTimeWorkRequestBuilder<SyncWorker>().setConstraints(online)
            // Before Android 12 this would need a foreground service, with its notification.
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) work.setExpedited(OutOfQuotaPolicy.RUN_AS_NON_EXPEDITED_WORK_REQUEST)
            WorkManager.getInstance(context).enqueueUniqueWork(name, ExistingWorkPolicy.REPLACE, work.build())
        }
    }
}

class BootReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) = async(context) {
        if (it.remote.signedIn) Background.update(context.applicationContext)
    }
}

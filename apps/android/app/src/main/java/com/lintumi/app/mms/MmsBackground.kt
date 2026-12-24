package com.lintumi.app.mms

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.telephony.SmsManager
import android.util.Log
import androidx.work.Constraints
import androidx.work.CoroutineWorker
import androidx.work.ExistingWorkPolicy
import androidx.work.NetworkType
import androidx.work.OneTimeWorkRequestBuilder
import androidx.work.WorkManager
import androidx.work.WorkerParameters
import com.lintumi.app.container
import kotlinx.coroutines.async
import kotlinx.coroutines.launch
import kotlinx.coroutines.withTimeoutOrNull
import java.util.concurrent.TimeUnit

/** Results from the system MMS service. In the manifest, so they arrive even after the process was killed. */
class MmsResultReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        val rowId = intent.data?.schemeSpecificPart?.toLongOrNull() ?: return
        val result = resultCode
        val mms = context.container.mms
        val scope = context.container.scope
        val work = scope.launch {
            try {
                when (intent.action) {
                    DOWNLOADED -> mms.onDownloadResult(rowId, result, intent.getIntExtra(SmsManager.EXTRA_MMS_HTTP_STATUS, 0))
                    SENT -> mms.onSendResult(rowId, result, intent.getByteArrayExtra(SmsManager.EXTRA_MMS_DATA))
                }
            } catch (e: Exception) {
                Log.e("Mms", "Could not handle the result for row $rowId: ${e.javaClass.simpleName}")
            }
        }
        val pending = goAsync()
        scope.launch {
            // The system stops apps that hold a broadcast for 10 seconds.
            withTimeoutOrNull(9_000) { work.join() }
            pending.finish()
        }
    }

    companion object {
        const val DOWNLOADED = "com.lintumi.app.mms.DOWNLOADED"
        const val SENT = "com.lintumi.app.mms.SENT"
    }
}

/** Repeats failed downloads and notices transfers that never reported back. */
class MmsRetryWorker(context: Context, parameters: WorkerParameters) : CoroutineWorker(context, parameters) {
    override suspend fun doWork(): Result {
        val container = applicationContext.container
        // In the scope of the app: planning the next pass replaces, and so cancels, this worker.
        container.scope.async { container.mms.recover() }.await()
        return Result.success()
    }

    companion object {
        fun schedule(context: Context, delayMillis: Long) {
            val request = OneTimeWorkRequestBuilder<MmsRetryWorker>()
                .setInitialDelay(delayMillis, TimeUnit.MILLISECONDS)
                .setConstraints(Constraints(requiredNetworkType = NetworkType.CONNECTED))
                .build()
            WorkManager.getInstance(context).enqueueUniqueWork("mms-retry", ExistingWorkPolicy.REPLACE, request)
        }
    }
}

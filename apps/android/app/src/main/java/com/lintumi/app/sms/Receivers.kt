package com.lintumi.app.sms

import android.app.Activity
import android.app.Service
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.os.IBinder
import android.provider.Telephony.Sms
import android.telephony.SmsMessage
import android.telephony.SubscriptionManager
import android.util.Log
import com.lintumi.app.AppContainer
import com.lintumi.app.container
import com.lintumi.app.core.MessageKind
import kotlinx.coroutines.launch

/** Keeps the process alive while [work] runs, within the ten seconds a broadcast allows. */
internal fun BroadcastReceiver.async(context: Context, work: suspend (AppContainer) -> Unit) {
    val pending = goAsync()
    val container = context.container
    container.scope.launch {
        try {
            work(container)
        } catch (error: Exception) {
            Log.e("lintumi", "Receiver failed: ${error.javaClass.simpleName}")
        } finally {
            pending.finish()
        }
    }
}

private fun Intent.subscription() =
    getIntExtra(SubscriptionManager.EXTRA_SUBSCRIPTION_INDEX, getIntExtra("subscription", SubscriptionManager.getDefaultSmsSubscriptionId()))

class SmsDeliverReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        if (intent.action != Sms.Intents.SMS_DELIVER_ACTION) return
        val parts = Sms.Intents.getMessagesFromIntent(intent)?.filterNotNull().orEmpty()
        val first = parts.firstOrNull() ?: return
        val incoming = RescueBox.Incoming(
            address = first.displayOriginatingAddress ?: first.originatingAddress.orEmpty(),
            body = parts.joinToString("") { it.displayMessageBody.orEmpty() },
            sentAt = first.timestampMillis,
            subscriptionId = intent.subscription(),
        )
        // Nobody else stores this message, so it is on disk before this method returns.
        val container = context.container
        val row = container.rescue.store(incoming)
        async(context) { if (row != null) it.onReceived(MessageKind.Sms, row) }
    }
}

class WapPushReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        val pdu = intent.getByteArrayExtra("data") ?: return
        val subscription = intent.subscription()
        val kept = context.container.rescue.keepPush(pdu, subscription)
        async(context) {
            it.mms.onPush(pdu, subscription)
            kept.delete()
        }
    }
}

class SmsStatusReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        val rowId = intent.data?.host?.toLongOrNull() ?: return
        val part = intent.data?.lastPathSegment?.toIntOrNull() ?: 0
        val last = part == intent.getIntExtra(TOTAL, 1) - 1
        val ok = resultCode == Activity.RESULT_OK
        val report = intent.getByteArrayExtra("pdu")
        val format = intent.getStringExtra("format")
        val action = intent.action
        async(context) { container ->
            val store = container.store
            // Another app took the role in the meantime: the texts are no longer ours to read or change.
            if (!store.isDefaultApp) return@async
            if (action == SENT) {
                val failed = store.message(MessageKind.Sms, rowId)?.status == com.lintumi.app.core.MessageStatus.Failed
                if (!ok) store.setOutgoing(rowId, Sms.MESSAGE_TYPE_FAILED, Sms.STATUS_FAILED)
                else if (last && !failed) store.setOutgoing(rowId, Sms.MESSAGE_TYPE_SENT)
            } else if (last && report != null) {
                // 3GPP TS 23.040: 0 to 31 delivered, 32 to 63 still trying, from 64 on failed.
                val status = SmsMessage.createFromPdu(report, format)?.status ?: return@async
                if (status in 0..31) store.setOutgoing(rowId, Sms.MESSAGE_TYPE_SENT, Sms.STATUS_COMPLETE)
            }
            container.onChanged()
        }
    }

    companion object {
        const val SENT = "com.lintumi.app.SENT"
        const val DELIVERED = "com.lintumi.app.DELIVERED"
        const val TOTAL = "total"
    }
}

/** "Can't talk now" replies from the phone app. */
class RespondService : Service() {
    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        val body = intent?.getStringExtra(Intent.EXTRA_TEXT)
        val to = intent?.data?.schemeSpecificPart?.substringBefore('?')?.split(',', ';')?.map(String::trim)?.filter(String::isNotEmpty).orEmpty()
        if (body.isNullOrEmpty() || to.isEmpty()) {
            stopSelf(startId)
            return START_NOT_STICKY
        }
        container.scope.launch {
            try {
                to.forEach { container.sender.send(listOf(it), body, null) }
            } finally {
                stopSelf(startId)
            }
        }
        return START_REDELIVER_INTENT
    }
}

package com.lintumi.app.sms

import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.os.Build
import android.provider.Telephony.Sms
import android.telephony.SmsManager
import android.telephony.SubscriptionManager
import androidx.core.net.toUri
import com.lintumi.app.core.AppException
import com.lintumi.app.core.Attachment
import com.lintumi.app.core.Message
import com.lintumi.app.core.MessageKind
import com.lintumi.app.core.MessageSender
import com.lintumi.app.core.MmsTransport
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

class SystemMessageSender(
    private val context: Context,
    private val store: SmsStore,
    private val mms: () -> MmsTransport,
    private val inPhone: (Int) -> Boolean,
) : MessageSender {
    override suspend fun send(addresses: List<String>, body: String, subscriptionId: Int?, attachments: List<Attachment>): Message =
        send(addresses, body, subscriptionId, attachments) { _, _ -> }

    /** [onStored] runs after the message is in the system store and before it goes to the radio. */
    suspend fun send(
        addresses: List<String>,
        body: String,
        subscriptionId: Int?,
        attachments: List<Attachment>,
        onStored: (MessageKind, Long) -> Unit,
    ): Message = withContext(Dispatchers.IO) {
        require(addresses.isNotEmpty() && (body.isNotEmpty() || attachments.isNotEmpty())) { "Nothing to send" }
        val subscription = given(subscriptionId) ?: SubscriptionManager.getDefaultSmsSubscriptionId()
        if (attachments.isNotEmpty() || addresses.size > 1) {
            val rowId = mms().send(addresses, body, subscription, attachments)
            onStored(MessageKind.Mms, rowId)
            return@withContext checkNotNull(store.message(MessageKind.Mms, rowId))
        }
        val rowId = store.insertOutgoing(addresses[0], body, subscription)
        onStored(MessageKind.Sms, rowId)
        transmit(rowId, addresses[0], body, subscription)
        checkNotNull(store.message(MessageKind.Sms, rowId))
    }

    /** Never another line than the one asked for: it would show the wrong number to who gets the text. */
    private fun given(subscriptionId: Int?): Int? {
        if (subscriptionId != null && !inPhone(subscriptionId)) throw AppException("sim_missing")
        return subscriptionId
    }

    override suspend fun retry(message: Message, subscriptionId: Int?): Unit = withContext(Dispatchers.IO) {
        val subscription = given(subscriptionId) ?: message.subscriptionId?.takeIf(inPhone) ?: SubscriptionManager.getDefaultSmsSubscriptionId()
        if (message.kind == MessageKind.Mms) {
            mms().retry(message.rowId, subscription)
        } else {
            store.setOutgoing(message.rowId, Sms.MESSAGE_TYPE_OUTBOX, Sms.STATUS_PENDING, subscription)
            transmit(message.rowId, message.addresses[0], message.body, subscription)
        }
    }

    private fun transmit(rowId: Long, address: String, body: String, subscription: Int) {
        try {
            val manager = smsManager(subscription)
            val parts = manager.divideMessage(body)
            val sent = ArrayList<PendingIntent>(parts.size)
            val delivered = ArrayList<PendingIntent>(parts.size)
            for (index in parts.indices) {
                sent += callback(SmsStatusReceiver.SENT, rowId, index, parts.size)
                delivered += callback(SmsStatusReceiver.DELIVERED, rowId, index, parts.size)
            }
            manager.sendMultipartTextMessage(address, null, parts, sent, delivered)
        } catch (_: Exception) {
            // No SIM, no permission or a bad number: the user sees "failed" and can retry.
            store.setOutgoing(rowId, Sms.MESSAGE_TYPE_FAILED, Sms.STATUS_FAILED)
        }
    }

    private fun smsManager(subscription: Int): SmsManager {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
            val manager = context.getSystemService(SmsManager::class.java)
            return if (subscription >= 0) manager.createForSubscriptionId(subscription) else manager
        }
        @Suppress("DEPRECATION")
        return if (subscription >= 0) SmsManager.getSmsManagerForSubscriptionId(subscription) else SmsManager.getDefault()
    }

    private fun callback(action: String, rowId: Long, part: Int, total: Int): PendingIntent {
        val intent = Intent(context, SmsStatusReceiver::class.java).setAction(action)
            .setData("lintumi-sms://$rowId/$part".toUri())
            .putExtra(SmsStatusReceiver.TOTAL, total)
        // Mutable: the system adds the delivery report to the intent. The target is explicit.
        val mutable = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) PendingIntent.FLAG_MUTABLE else 0
        return PendingIntent.getBroadcast(context, 0, intent, PendingIntent.FLAG_UPDATE_CURRENT or mutable)
    }
}

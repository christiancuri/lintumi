package com.lintumi.app.mms

import android.app.Activity
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.os.Build
import android.provider.Telephony.Mms
import android.telephony.SmsManager
import android.util.Log
import androidx.core.net.toUri
import com.lintumi.app.core.AppException
import com.lintumi.app.core.Attachment
import com.lintumi.app.core.MmsTransport
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import java.io.IOException

/**
 * MMS over the system's own MMS service. The service only moves bytes: for the default SMS app it neither stores
 * messages nor answers the MMSC, so both happen here.
 */
class AospMmsTransport(
    context: Context,
    private val onReceived: suspend (rowId: Long, subscriptionId: Int) -> Unit,
    private val onStateChanged: suspend (rowId: Long) -> Unit,
) : MmsTransport {
    private val context = context.applicationContext
    private val store = MmsStore(this.context)
    private val files = MmsFiles(this.context)
    private val carrier = Carrier(this.context)
    private val images = MmsImages(this.context.contentResolver)

    // Held while the store and the files change together. Callbacks run outside of it.
    private val lock = Mutex()

    /** Throws when the notification cannot be stored: the caller must then keep the PDU. */
    override suspend fun onPush(pdu: ByteArray, subscriptionId: Int): Unit = withContext(Dispatchers.IO) {
        val now = nowSeconds()
        val notification = PduDecoder.decode(pdu, now) as? NotificationInd
        if (notification == null) {
            Log.i(TAG, "Ignored a push that is not a usable notification")
            return@withContext
        }
        lock.withLock {
            val append = carrier.limits(subscriptionId).appendTransactionId && notification.contentLocation.endsWith('=')
            val location = notification.contentLocation + if (append) notification.transactionId else ""
            if (store.isReceived(location, notification.transactionId)) {
                // The MMSC repeats itself when it missed our answer.
                acknowledge(System.nanoTime(), notification.transactionId, location, subscriptionId)
                return@withLock
            }
            val row = store.notificationsAt(location).firstOrNull() ?: store.insertNotification(
                notification, location, notification.expiresAt ?: (now + DEFAULT_EXPIRY), now, subscriptionId,
            )
            download(row)
            scheduleNextPass()
        }
    }

    override suspend fun send(
        addresses: List<String>,
        body: String,
        subscriptionId: Int,
        attachments: List<Attachment>,
    ): Long = withContext(Dispatchers.IO) {
        val to = addresses.map(String::trim).filter(String::isNotEmpty).distinct()
        val limits = carrier.limits(subscriptionId)
        if (to.isEmpty()) throw AppException("no_recipients")
        if (to.size > limits.maxRecipients) throw AppException("too_many_recipients")
        val parts = buildParts(body, attachments, limits)
        lock.withLock {
            val now = nowSeconds()
            val transactionId = "T${System.currentTimeMillis().toString(16)}"
            val id = store.insertOutgoing(to, parts, transactionId, now, subscriptionId)
            transmit(id, subscriptionId)
            scheduleNextPass()
            id
        }
    }

    /** Downloads a waiting message again, or sends a failed one again. Anything else is left alone. */
    override suspend fun retry(rowId: Long, subscriptionId: Int): Unit = withContext(Dispatchers.IO) {
        val resent = lock.withLock {
            val row = store.row(rowId) ?: return@withLock false
            when {
                row.type == Pdu.TYPE_NOTIFICATION_IND -> {
                    // Only the SIM that got the notification can reach the message.
                    download(if (carrier.isActive(row.subscriptionId)) row else row.copy(subscriptionId = subscriptionId))
                    scheduleNextPass()
                    false
                }
                // One still in the outbox may yet be sent: a second copy is worse than waiting.
                row.type == Pdu.TYPE_SEND_REQ && row.box == Mms.MESSAGE_BOX_FAILED -> {
                    store.moveTo(rowId, Mms.MESSAGE_BOX_OUTBOX) {
                        put(Mms.DATE, nowSeconds())
                        put(Mms.SUBSCRIPTION_ID, subscriptionId)
                        putNull(Mms.RESPONSE_STATUS)
                    }
                    transmit(rowId, subscriptionId)
                    scheduleNextPass()
                    true
                }
                else -> false
            }
        }
        if (resent) onStateChanged(rowId)
    }

    /**
     * Picks up what a killed process or a reboot left behind: finishes stored downloads, starts the missing ones
     * again and gives up on sends without a result. Safe to call at any time; also runs from [MmsRetryWorker].
     */
    suspend fun recover(): Unit = withContext(Dispatchers.IO) {
        val received = mutableListOf<Received>()
        val failed = mutableListOf<Long>()
        lock.withLock {
            for (row in store.outbox()) {
                if (files.timeLeft(files.outgoing(row.id)) > 0) continue
                // It may have been sent, so nothing goes out again unless the user asks.
                sendFailed(row.id, null)
                failed += row.id
            }
            for (row in store.waitingDownloads()) {
                val file = files.incoming(row.id)
                when {
                    // The result normally follows the last byte at once; without it the file is all we get.
                    file.length() > 0 -> if (files.age(file) > SETTLE) receive(row)?.let(received::add)
                    canDownload(row) -> download(row)
                }
            }
            files.cleanUp()
            scheduleNextPass()
        }
        failed.forEach { onStateChanged(it) }
        received.forEach { onReceived(it.rowId, it.subscriptionId) }
    }

    internal suspend fun onDownloadResult(rowId: Long, result: Int, httpStatus: Int): Unit = withContext(Dispatchers.IO) {
        val received = lock.withLock {
            val row = store.row(rowId)?.takeIf { it.type == Pdu.TYPE_NOTIFICATION_IND }
            if (row == null) {
                files.incoming(rowId).delete()
                return@withLock null
            }
            val received = if (result == Activity.RESULT_OK) {
                receive(row)
            } else {
                Log.w(TAG, "Download of row $rowId failed: $result, HTTP $httpStatus")
                downloadFailed(row, gone = result == SmsManager.MMS_ERROR_HTTP_FAILURE && httpStatus in GONE)
                null
            }
            scheduleNextPass()
            received
        }
        received?.let { onReceived(it.rowId, it.subscriptionId) }
    }

    internal suspend fun onSendResult(rowId: Long, result: Int, response: ByteArray?): Unit = withContext(Dispatchers.IO) {
        val changed = lock.withLock {
            files.outgoing(rowId).delete()
            val row = store.row(rowId) ?: return@withLock false
            if (row.type != Pdu.TYPE_SEND_REQ || row.box == Mms.MESSAGE_BOX_SENT) return@withLock false
            val answer = response?.let(PduDecoder::decode) as? SendConf
            // The upload worked. Without a readable answer, "failed" would invite sending it twice.
            val accepted = answer?.responseStatus == null || answer.responseStatus == Pdu.STATUS_OK
            if (result == Activity.RESULT_OK && accepted) {
                store.moveTo(rowId, Mms.MESSAGE_BOX_SENT) {
                    put(Mms.RESPONSE_STATUS, Pdu.STATUS_OK)
                    put(Mms.MESSAGE_ID, answer?.messageId)
                }
            } else {
                Log.w(TAG, "Sending row $rowId failed: $result, MMSC status ${answer?.responseStatus}")
                sendFailed(rowId, answer?.responseStatus)
            }
            true
        }
        if (changed) onStateChanged(rowId)
    }

    private class Received(val rowId: Long, val subscriptionId: Int)

    private fun canDownload(row: MmsStore.Row) =
        row.status != MmsStore.DOWNLOAD_REFUSED && row.expiresAt > nowSeconds() && row.contentLocation != null

    private fun download(row: MmsStore.Row) {
        val file = files.incoming(row.id)
        if (files.timeLeft(file) > 0) return
        try {
            files.write(file, ByteArray(0))
            store.setDownloadStatus(row.id, MmsStore.DOWNLOADING)
            carrier.smsManager(row.subscriptionId).downloadMultimediaMessage(
                context, row.contentLocation, files.uri(file), null, resultIntent(MmsResultReceiver.DOWNLOADED, row.id),
            )
        } catch (e: RuntimeException) {
            Log.w(TAG, "Could not start the download of row ${row.id}: ${e.javaClass.simpleName}")
            downloadFailed(row, gone = false)
        } catch (e: IOException) {
            Log.w(TAG, "Could not start the download of row ${row.id}: ${e.javaClass.simpleName}")
            downloadFailed(row, gone = false)
        }
    }

    private fun downloadFailed(row: MmsStore.Row, gone: Boolean) {
        files.incoming(row.id).delete()
        val final = gone || row.expiresAt <= nowSeconds()
        store.setDownloadStatus(row.id, if (final) MmsStore.DOWNLOAD_REFUSED else MmsStore.DOWNLOAD_FAILED)
    }

    /** Stores a downloaded message in place of its notification. Null when it failed or was a repeat. */
    private fun receive(row: MmsStore.Row): Received? {
        val file = files.incoming(row.id)
        val pdu = if (file.length() in 1..PduDecoder.MAX_PDU_BYTES) {
            PduDecoder.decode(file.readBytes()) as? RetrieveConf
        } else {
            null
        }
        val status = pdu?.retrieveStatus ?: Pdu.STATUS_OK
        if (pdu == null || status != Pdu.STATUS_OK) {
            Log.w(TAG, "Row ${row.id} has no usable message: ${if (pdu == null) "not readable" else "status $status"}")
            downloadFailed(row, gone = status >= Pdu.PERMANENT_FAILURE)
            return null
        }
        val location = row.contentLocation.orEmpty()
        val transactionId = row.transactionId.orEmpty()
        val repeated = store.isReceived(location, transactionId) ||
            pdu.messageId != null && store.isReceived(pdu.messageId, row.subscriptionId)
        val stored = if (repeated) null else try {
            store(row, pdu)
        } catch (e: Exception) {
            // The file stays, so the next pass can store it without another download.
            Log.w(TAG, "Could not store row ${row.id}: ${e.javaClass.simpleName}")
            store.setDownloadStatus(row.id, MmsStore.DOWNLOAD_FAILED)
            return null
        }
        store.notificationsAt(location).forEach { store.delete(it.id) }
        file.delete()
        // Only now may the MMSC drop its copy.
        acknowledge(row.id, transactionId, location, row.subscriptionId)
        return stored?.let { Received(it, row.subscriptionId) }
    }

    private fun store(row: MmsStore.Row, pdu: RetrieveConf): Long {
        val from = pdu.from ?: store.sender(row.id)
        val own = carrier.ownNumber(row.subscriptionId)
        val threadId = store.threadFor(otherPeople(from, pdu.to, pdu.cc) { own != null && carrier.isSameNumber(it, own) })
        val target = if (threadId == row.threadId) row else store.moveNotification(row, threadId)
        store.fill(target, pdu, from)
        return target.id
    }

    /** M-NotifyResp.ind. No M-Acknowledge.ind: that one only follows a NotifyResp with status "deferred", never sent here. */
    private fun acknowledge(key: Long, transactionId: String, location: String, subscriptionId: Int) {
        if (transactionId.isEmpty()) return
        try {
            val file = files.acknowledgement(key)
            files.write(file, PduEncoder.encodeNotifyResp(transactionId))
            val url = location.takeIf { carrier.limits(subscriptionId).answerAtContentLocation }
            carrier.smsManager(subscriptionId).sendMultimediaMessage(context, files.uri(file), url, null, null)
        } catch (e: Exception) {
            // The message is safe; at worst the MMSC sends the notification again.
            Log.w(TAG, "Could not answer the MMSC: ${e.javaClass.simpleName}")
        }
    }

    private fun transmit(rowId: Long, subscriptionId: Int) {
        try {
            val row = checkNotNull(store.row(rowId))
            val file = files.outgoing(rowId)
            files.write(file, PduEncoder.encode(store.outgoing(row)))
            carrier.smsManager(subscriptionId).sendMultimediaMessage(
                context, files.uri(file), null, null, resultIntent(MmsResultReceiver.SENT, rowId),
            )
        } catch (e: Exception) {
            Log.w(TAG, "Could not start sending row $rowId: ${e.javaClass.simpleName}")
            sendFailed(rowId, null)
        }
    }

    private fun sendFailed(rowId: Long, status: Int?) {
        files.outgoing(rowId).delete()
        store.moveTo(rowId, Mms.MESSAGE_BOX_FAILED) { put(Mms.RESPONSE_STATUS, status) }
    }

    private fun buildParts(body: String, attachments: List<Attachment>, limits: CarrierLimits): List<MmsPart> {
        val text = body.toByteArray()
        var left = limits.maxBytes - HEADER_BYTES - PART_HEADER_BYTES * (attachments.size + 2) - text.size
        val content = arrayOfNulls<Pair<String, ByteArray>>(attachments.size)
        val (pictures, others) = attachments.withIndex().partition { it.value.mime.startsWith("image/") }
        try {
            for ((index, item) in others) {
                val data = if (left < 0) null else context.contentResolver.readUpTo(item.uri, left)
                content[index] = item.mime.lowercase() to (data ?: throw AppException("attachment_too_large"))
                left -= data.size
            }
            // Smallest first: what one does not use goes to the ones after it.
            pictures.sortedBy { it.value.size }.forEachIndexed { done, (index, item) ->
                val budget = left / (pictures.size - done)
                val fitted = images.fit(item.uri, item.mime.lowercase(), budget, limits.maxImageWidth, limits.maxImageHeight)
                content[index] = fitted ?: throw AppException("attachment_too_large")
                left -= fitted.second.size
            }
        } catch (_: IOException) {
            throw AppException("attachment_unreadable")
        } catch (_: SecurityException) {
            throw AppException("attachment_unreadable")
        }
        if (left < 0) throw AppException("message_too_large")

        val names = uniqueNames(
            attachments.mapIndexed { index, item ->
                val (mime, _) = checkNotNull(content[index])
                // A recompressed image changed type, and its name has to follow.
                safeName(if (mime == item.mime.lowercase()) item.name else item.name.substringBeforeLast('.'), index, mime)
            },
        )
        val parts = buildList {
            if (body.isNotEmpty()) add(MmsPart(Pdu.TEXT_PLAIN, text, MmsCharsets.UTF_8, "text.txt", "text", "text.txt"))
            names.forEachIndexed { index, name ->
                val (mime, data) = checkNotNull(content[index])
                val unique = if (name == "text.txt" || name == "smil.xml") "file-$name" else name
                add(MmsPart(mime, data, null, unique, unique.substringBeforeLast('.') + index, unique))
            }
        }
        return listOf(smilFor(parts)) + parts
    }

    private fun resultIntent(action: String, rowId: Long): PendingIntent {
        // The data makes the intent of each row a different one.
        val intent = Intent(action, "lintumi-mms:$rowId".toUri(), context, MmsResultReceiver::class.java)
        // Mutable, because the system adds the answer of the MMSC to it.
        val mutable = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) PendingIntent.FLAG_MUTABLE else 0
        return PendingIntent.getBroadcast(context, 0, intent, PendingIntent.FLAG_UPDATE_CURRENT or mutable)
    }

    private fun scheduleNextPass() {
        val now = nowSeconds()
        val downloads = store.waitingDownloads().filter(::canDownload).map { row ->
            // Waits as long as the message is old: often at first, then every few hours until it expires.
            files.timeLeft(files.incoming(row.id)).takeIf { it > 0 } ?: ((now - row.date) * 1000).coerceIn(FIRST_RETRY, LAST_RETRY)
        }
        val sends = store.outbox().map { files.timeLeft(files.outgoing(it.id)) }
        (downloads + sends).minOrNull()?.let { MmsRetryWorker.schedule(context, it + SETTLE) }
    }

    private fun nowSeconds() = System.currentTimeMillis() / 1000

    private companion object {
        const val TAG = "Mms"
        const val DEFAULT_EXPIRY = 7L * 24 * 60 * 60
        const val SETTLE = 30_000L
        const val FIRST_RETRY = 60_000L
        const val LAST_RETRY = 6 * 60 * 60_000L
        const val HEADER_BYTES = 4096
        const val PART_HEADER_BYTES = 512
        val GONE = setOf(404, 410)
    }
}

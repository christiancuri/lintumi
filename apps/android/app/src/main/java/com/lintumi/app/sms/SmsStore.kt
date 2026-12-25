package com.lintumi.app.sms

import android.app.role.RoleManager
import android.content.ContentUris
import android.content.ContentValues
import android.content.Context
import android.database.Cursor
import android.net.Uri
import android.provider.Telephony.Mms
import android.provider.Telephony.Sms
import android.provider.Telephony.Threads
import android.telephony.SubscriptionManager
import androidx.core.net.toUri
import com.lintumi.app.core.Attachment
import com.lintumi.app.core.Download
import com.lintumi.app.core.Message
import com.lintumi.app.core.MessageKind
import com.lintumi.app.core.MessageStatus

/** Direct access to the system SMS and MMS tables. Every call blocks: use an IO dispatcher. */
class SmsStore(private val context: Context) {
    private val resolver get() = context.contentResolver

    // Sms.getDefaultSmsPackage() answered another app on Android 17 while this one held the role.
    val isDefaultApp: Boolean get() = context.getSystemService(RoleManager::class.java).isRoleHeld(RoleManager.ROLE_SMS)

    fun insertIncoming(address: String, body: String, sentAt: Long, subscriptionId: Int): Uri {
        val values = ContentValues().apply {
            put(Sms.ADDRESS, address)
            put(Sms.BODY, body)
            put(Sms.DATE, System.currentTimeMillis())
            put(Sms.DATE_SENT, sentAt)
            put(Sms.READ, 0)
            put(Sms.SEEN, 0)
            put(Sms.TYPE, Sms.MESSAGE_TYPE_INBOX)
            put(Sms.SUBSCRIPTION_ID, subscriptionId)
            put(Sms.THREAD_ID, Threads.getOrCreateThreadId(context, address))
        }
        return checkNotNull(resolver.insert(Sms.Inbox.CONTENT_URI, values)) { "The SMS store refused a message" }
    }

    fun insertOutgoing(address: String, body: String, subscriptionId: Int): Long {
        val values = ContentValues().apply {
            put(Sms.ADDRESS, address)
            put(Sms.BODY, body)
            put(Sms.DATE, System.currentTimeMillis())
            put(Sms.READ, 1)
            put(Sms.SEEN, 1)
            put(Sms.TYPE, Sms.MESSAGE_TYPE_OUTBOX)
            put(Sms.STATUS, Sms.STATUS_PENDING)
            put(Sms.SUBSCRIPTION_ID, subscriptionId)
            put(Sms.THREAD_ID, Threads.getOrCreateThreadId(context, address))
        }
        return ContentUris.parseId(checkNotNull(resolver.insert(Sms.CONTENT_URI, values)) { "The SMS store refused a message" })
    }

    fun setOutgoing(rowId: Long, type: Int, status: Int? = null, subscriptionId: Int? = null) {
        val values = ContentValues().apply {
            put(Sms.TYPE, type)
            if (subscriptionId != null) put(Sms.SUBSCRIPTION_ID, subscriptionId)
            if (status != null) put(Sms.STATUS, status)
        }
        resolver.update(ContentUris.withAppendedId(Sms.CONTENT_URI, rowId), values, null, null)
    }

    /** Newest first. */
    fun sms(where: String? = null, args: Array<String>? = null, limit: Int = Int.MAX_VALUE): List<Message> {
        val cursor = resolver.query(Sms.CONTENT_URI, SMS_COLUMNS, if (where == null) SMS_SHOWN else "$SMS_SHOWN AND ($where)", args, "${Sms.DATE} DESC")
        return checkNotNull(cursor) { "The SMS store is not readable" }.use {
            buildList { while (size < limit && it.moveToNext()) add(it.toSms()) }
        }
    }

    fun mms(where: String? = null, args: Array<String>? = null, addresses: (Long) -> List<String>? = { null }): List<Message> {
        val cursor = resolver.query(Mms.CONTENT_URI, MMS_COLUMNS, if (where == null) MMS_SHOWN else "$MMS_SHOWN AND ($where)", args, "${Mms.DATE} DESC")
        return checkNotNull(cursor) { "The MMS store is not readable" }.use {
            buildList { while (it.moveToNext()) add(it.toMms(addresses)) }
        }
    }

    /** Every message without its content, newest first in each table. Far cheaper than reading all of them, above all for MMS. */
    fun heads(): List<MessageHead> = buildList {
        val smsColumns = arrayOf(Sms._ID, Sms.THREAD_ID, Sms.DATE, Sms.READ, Sms.TYPE)
        val sms = resolver.query(Sms.CONTENT_URI, smsColumns, SMS_SHOWN, null, "${Sms.DATE} DESC")
        checkNotNull(sms) { "The SMS store is not readable" }.use {
            while (it.moveToNext()) {
                val unread = it.getInt(3) == 0 && it.getInt(4) == Sms.MESSAGE_TYPE_INBOX
                add(MessageHead(MessageKind.Sms, it.getLong(0), it.getLong(1), it.getLong(2), unread))
            }
        }
        val mmsColumns = arrayOf(Mms._ID, Mms.THREAD_ID, Mms.DATE, Mms.READ, Mms.MESSAGE_BOX)
        val mms = resolver.query(Mms.CONTENT_URI, mmsColumns, MMS_SHOWN, null, "${Mms.DATE} DESC")
        checkNotNull(mms) { "The MMS store is not readable" }.use {
            while (it.moveToNext()) {
                val unread = it.getInt(3) == 0 && it.getInt(4) == Mms.MESSAGE_BOX_INBOX
                add(MessageHead(MessageKind.Mms, it.getLong(0), it.getLong(1), it.getLong(2) * 1000, unread))
            }
        }
    }

    /** The full messages behind [heads]. One deleted in the meantime is left out. */
    fun messages(heads: Collection<MessageHead>, addresses: (Long) -> List<String>?): List<Message> {
        val (sms, mms) = heads.partition { it.kind == MessageKind.Sms }
        fun ids(rows: List<MessageHead>) = rows.joinToString(",", "(", ")") { "${it.rowId}" }
        return (if (sms.isEmpty()) emptyList() else sms("${Sms._ID} IN ${ids(sms)}")) +
            if (mms.isEmpty()) emptyList() else mms("${Mms._ID} IN ${ids(mms)}", addresses = addresses)
    }

    fun message(kind: MessageKind, rowId: Long): Message? = when (kind) {
        MessageKind.Sms -> sms("${Sms._ID} = ?", arrayOf("$rowId")).firstOrNull()
        MessageKind.Mms -> mms("${Mms._ID} = ?", arrayOf("$rowId")).firstOrNull()
    }

    fun delete(kind: MessageKind, rowId: Long) {
        resolver.delete(ContentUris.withAppendedId(if (kind == MessageKind.Sms) Sms.CONTENT_URI else Mms.CONTENT_URI, rowId), null, null)
    }

    fun deleteThread(threadId: Long) {
        resolver.delete(ContentUris.withAppendedId(Threads.CONTENT_URI, threadId), null, null)
    }

    fun markRead(threadId: Long, upTo: Long = Long.MAX_VALUE) {
        val values = ContentValues().apply { put(Sms.READ, 1); put(Sms.SEEN, 1) }
        resolver.update(Sms.CONTENT_URI, values, "${Sms.THREAD_ID} = ? AND ${Sms.READ} = 0 AND ${Sms.DATE} <= ?", arrayOf("$threadId", "$upTo"))
        val seconds = if (upTo == Long.MAX_VALUE) upTo else upTo / 1000
        resolver.update(Mms.CONTENT_URI, values, "${Mms.THREAD_ID} = ? AND ${Mms.READ} = 0 AND ${Mms.DATE} <= ?", arrayOf("$threadId", "$seconds"))
    }

    /** Thread id to its addresses. Some vendors change this table, so callers need a fallback. */
    fun threadAddresses(): Map<Long, List<String>> = runCatching {
        val canonical = HashMap<String, String>()
        resolver.query("content://mms-sms/canonical-addresses".toUri(), null, null, null, null)?.use {
            val id = it.getColumnIndexOrThrow("_id")
            val address = it.getColumnIndexOrThrow("address")
            while (it.moveToNext()) canonical[it.getString(id)] = it.getString(address).orEmpty()
        }
        val threads = HashMap<Long, List<String>>()
        val uri = "content://mms-sms/conversations?simple=true".toUri()
        resolver.query(uri, arrayOf("_id", "recipient_ids"), null, null, null)?.use {
            while (it.moveToNext()) {
                threads[it.getLong(0)] = it.getString(1).orEmpty().split(' ').mapNotNull { id -> canonical[id]?.takeIf(String::isNotBlank) }
            }
        }
        threads
    }.getOrDefault(emptyMap())

    private fun slot(subscriptionId: Int): Int? =
        if (subscriptionId < 0) null else SubscriptionManager.getSlotIndex(subscriptionId).takeIf { it >= 0 }?.plus(1)

    private fun Cursor.toSms(): Message {
        val address = getString(2).orEmpty()
        val body = getString(3).orEmpty()
        val type = getInt(5)
        val status = when (type) {
            Sms.MESSAGE_TYPE_INBOX -> MessageStatus.Received
            Sms.MESSAGE_TYPE_SENT -> if (getInt(6) == Sms.STATUS_COMPLETE) MessageStatus.Delivered else MessageStatus.Sent
            Sms.MESSAGE_TYPE_FAILED -> MessageStatus.Failed
            else -> MessageStatus.Pending
        }
        val incoming = status == MessageStatus.Received
        return Message(
            kind = MessageKind.Sms,
            rowId = getLong(0),
            threadId = getLong(1),
            addresses = listOf(address),
            from = address.takeIf { incoming },
            body = body,
            at = getLong(4),
            status = status,
            read = getInt(7) != 0,
            simSlot = slot(getInt(8)),
            code = if (incoming) CodeDetector.find(body) else null,
            subscriptionId = subscription(8),
        )
    }

    private fun Cursor.toMms(addresses: (Long) -> List<String>?): Message {
        val id = getLong(0)
        val threadId = getLong(1)
        val status = when (getInt(3)) {
            Mms.MESSAGE_BOX_INBOX -> MessageStatus.Received
            Mms.MESSAGE_BOX_SENT -> MessageStatus.Sent
            Mms.MESSAGE_BOX_FAILED -> MessageStatus.Failed
            else -> MessageStatus.Pending
        }
        val people = mmsAddresses(id)
        val from = people.firstOrNull { it.first == FROM }?.second
        val (partText, files) = parts(id)
        // The column holds the UTF-8 bytes, one per character.
        val subject = getString(6)?.let { String(it.toByteArray(Charsets.ISO_8859_1), Charsets.UTF_8) }?.takeIf(String::isNotBlank)
        val text = listOfNotNull(subject.takeIf { it != partText }, partText.takeIf(String::isNotEmpty)).joinToString("\n")
        val download = if (getInt(7) != NOTIFICATION) null else when (getInt(8)) {
            0x82 -> Download.Failed
            0x87 -> Download.Gone
            else -> Download.Running
        }
        return Message(
            kind = MessageKind.Mms,
            rowId = id,
            threadId = threadId,
            addresses = addresses(threadId)?.takeIf { it.isNotEmpty() }
                ?: if (status == MessageStatus.Received) listOfNotNull(from) else people.filter { it.first != FROM }.map { it.second },
            from = from.takeIf { status == MessageStatus.Received },
            body = text,
            at = getLong(2) * 1000,
            status = status,
            read = getInt(4) != 0,
            simSlot = slot(getInt(5)),
            attachments = files,
            download = download,
            subscriptionId = subscription(5),
        )
    }

    private fun Cursor.subscription(column: Int): Int? = if (isNull(column)) null else getInt(column).takeIf { it >= 0 }

    private fun mmsAddresses(id: Long): List<Pair<Int, String>> = buildList {
        resolver.query("content://mms/$id/addr".toUri(), arrayOf("type", "address"), null, null, null)?.use {
            while (it.moveToNext()) {
                val address = it.getString(1)
                if (!address.isNullOrBlank() && address != "insert-address-token") add(it.getInt(0) to address)
            }
        }
    }

    private fun parts(id: Long): Pair<String, List<Attachment>> {
        val text = StringBuilder()
        val files = mutableListOf<Attachment>()
        resolver.query("content://mms/$id/part".toUri(), arrayOf("_id", "ct", "text", "name", "cl", "_data"), null, null, null)?.use {
            while (it.moveToNext()) {
                val uri = "content://mms/part/${it.getLong(0)}".toUri()
                val mime = it.getString(1).orEmpty()
                when {
                    mime == "application/smil" -> Unit
                    mime == "text/plain" -> {
                        val part = if (it.getString(5) == null) it.getString(2) else runCatching {
                            resolver.openInputStream(uri)?.use { stream -> stream.readBytes().decodeToString() }
                        }.getOrNull()
                        if (!part.isNullOrEmpty()) {
                            if (text.isNotEmpty()) text.append('\n')
                            text.append(part)
                        }
                    }
                    else -> {
                        val size = runCatching { resolver.openFileDescriptor(uri, "r")?.use { file -> file.statSize } }.getOrNull() ?: 0
                        files += Attachment(uri, mime, it.getString(3) ?: it.getString(4) ?: "file", size)
                    }
                }
            }
        }
        return text.toString() to files
    }

    private companion object {
        const val FROM = 137
        const val NOTIFICATION = 130
        const val SMS_SHOWN = "${Sms.TYPE} != ${Sms.MESSAGE_TYPE_DRAFT}"
        const val MMS_SHOWN = "${Mms.MESSAGE_TYPE} IN (128, 130, 132) AND ${Mms.MESSAGE_BOX} != ${Mms.MESSAGE_BOX_DRAFTS}"
        val SMS_COLUMNS = arrayOf(Sms._ID, Sms.THREAD_ID, Sms.ADDRESS, Sms.BODY, Sms.DATE, Sms.TYPE, Sms.STATUS, Sms.READ, Sms.SUBSCRIPTION_ID)
        val MMS_COLUMNS = arrayOf(Mms._ID, Mms.THREAD_ID, Mms.DATE, Mms.MESSAGE_BOX, Mms.READ, Mms.SUBSCRIPTION_ID, Mms.SUBJECT, Mms.MESSAGE_TYPE, Mms.STATUS)
    }
}

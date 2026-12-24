package com.lintumi.app.mms

import android.content.ContentUris
import android.content.ContentValues
import android.content.Context
import android.database.Cursor
import android.net.Uri
import android.provider.Telephony.Mms
import android.provider.Telephony.Threads
import androidx.core.net.toUri
import java.io.IOException

/** Direct access to the MMS tables of the system store. Every call blocks. */
internal class MmsStore(private val context: Context) {
    private val resolver = context.contentResolver

    data class Row(
        val id: Long,
        val type: Int,
        val box: Int,
        val threadId: Long,
        val subscriptionId: Int,
        val contentLocation: String?,
        val transactionId: String?,
        val subject: String?,
        /** Seconds, like every date in this table. */
        val date: Long,
        val expiresAt: Long,
        val size: Long,
        val status: Int,
    )

    fun row(id: Long): Row? = rows("${Mms._ID} = ?", "$id").firstOrNull()

    fun waitingDownloads(): List<Row> = rows(
        "${Mms.MESSAGE_TYPE} = ? AND ${Mms.MESSAGE_BOX} = ? AND ${Mms.CREATOR} = ?",
        "${Pdu.TYPE_NOTIFICATION_IND}", "${Mms.MESSAGE_BOX_INBOX}", context.packageName,
    )

    fun outbox(): List<Row> = rows(
        "${Mms.MESSAGE_TYPE} = ? AND ${Mms.MESSAGE_BOX} = ? AND ${Mms.CREATOR} = ?",
        "${Pdu.TYPE_SEND_REQ}", "${Mms.MESSAGE_BOX_OUTBOX}", context.packageName,
    )

    fun notificationsAt(location: String): List<Row> = rows(
        "${Mms.MESSAGE_TYPE} = ? AND ${Mms.CONTENT_LOCATION} = ?", "${Pdu.TYPE_NOTIFICATION_IND}", location,
    )

    fun isReceived(location: String, transactionId: String): Boolean = rows(
        "${Mms.MESSAGE_TYPE} = ? AND ${Mms.CONTENT_LOCATION} = ? AND ${Mms.TRANSACTION_ID} = ?",
        "${Pdu.TYPE_RETRIEVE_CONF}", location, transactionId,
    ).isNotEmpty()

    fun isReceived(messageId: String, subscriptionId: Int): Boolean = rows(
        "${Mms.MESSAGE_TYPE} = ? AND ${Mms.MESSAGE_ID} = ? AND ${Mms.SUBSCRIPTION_ID} = ?",
        "${Pdu.TYPE_RETRIEVE_CONF}", messageId, "$subscriptionId",
    ).isNotEmpty()

    private fun rows(where: String, vararg args: String): List<Row> =
        resolver.query(Mms.CONTENT_URI, COLUMNS, where, args, null)?.use {
            buildList { while (it.moveToNext()) add(it.toRow()) }
        }.orEmpty()

    private fun Cursor.toRow() = Row(
        id = getLong(0),
        type = getInt(1),
        box = getInt(2),
        threadId = getLong(3),
        subscriptionId = if (isNull(4)) -1 else getInt(4),
        contentLocation = getString(5),
        transactionId = getString(6),
        subject = getString(7),
        date = getLong(8),
        expiresAt = getLong(9),
        size = getLong(10),
        status = getInt(11),
    )

    fun threadFor(addresses: Collection<String>): Long =
        Threads.getOrCreateThreadId(context, addresses.ifEmpty { listOf(UNKNOWN_SENDER) }.toSet())

    fun insertNotification(pdu: NotificationInd, location: String, expiresAt: Long, now: Long, subscriptionId: Int): Row {
        val values = ContentValues().apply {
            put(Mms.CONTENT_LOCATION, location)
            put(Mms.TRANSACTION_ID, pdu.transactionId)
            put(Mms.EXPIRY, expiresAt)
            put(Mms.MESSAGE_SIZE, pdu.size)
            put(Mms.SUBJECT, pdu.subject?.let(::toColumn))
            put(Mms.DATE, now)
            put(Mms.THREAD_ID, threadFor(listOfNotNull(pdu.from)))
            put(Mms.SUBSCRIPTION_ID, subscriptionId)
        }
        return insertNotification(values, pdu.from)
    }

    /**
     * Moves a notification to another conversation, for a message that turned out to be from a group.
     * A new row, because only a delete makes the store refresh or drop the conversation it leaves.
     */
    fun moveNotification(row: Row, threadId: Long): Row {
        val values = ContentValues().apply {
            put(Mms.CONTENT_LOCATION, row.contentLocation)
            put(Mms.TRANSACTION_ID, row.transactionId)
            put(Mms.EXPIRY, row.expiresAt)
            put(Mms.MESSAGE_SIZE, row.size)
            put(Mms.SUBJECT, row.subject)
            put(Mms.DATE, row.date)
            put(Mms.THREAD_ID, threadId)
            put(Mms.SUBSCRIPTION_ID, row.subscriptionId)
        }
        return insertNotification(values, sender(row.id)).also { delete(row.id) }
    }

    private fun insertNotification(values: ContentValues, from: String?): Row {
        values.put(Mms.MESSAGE_TYPE, Pdu.TYPE_NOTIFICATION_IND)
        values.put(Mms.MMS_VERSION, Pdu.VERSION_1_2)
        values.put(Mms.MESSAGE_CLASS, "personal")
        values.put(Mms.SUBJECT_CHARSET, MmsCharsets.UTF_8)
        values.put(Mms.READ, 0)
        values.put(Mms.SEEN, 0)
        val id = insert(Mms.Inbox.CONTENT_URI, values)
        insertAddress(id, from ?: UNKNOWN_SENDER, Pdu.FROM)
        return checkNotNull(row(id)) { "The MMS store lost a row" }
    }

    fun sender(id: Long): String? = addresses(id, Pdu.FROM).firstOrNull()?.takeIf { it != UNKNOWN_SENDER }

    /** Turns the notification into the message. The row changes type last, so a crash before that loses nothing. */
    fun fill(row: Row, pdu: RetrieveConf, from: String?) {
        val uri = uriOf(row.id)
        resolver.delete(uri.child("part"), null, null)
        resolver.delete(uri.child("addr"), null, null)
        insertAddress(row.id, from ?: UNKNOWN_SENDER, Pdu.FROM)
        pdu.to.forEach { insertAddress(row.id, it, Pdu.TO) }
        pdu.cc.forEach { insertAddress(row.id, it, Pdu.CC) }
        insertParts(row.id, pdu.parts)
        val values = ContentValues().apply {
            put(Mms.MESSAGE_TYPE, Pdu.TYPE_RETRIEVE_CONF)
            put(Mms.MESSAGE_ID, pdu.messageId)
            put(Mms.CONTENT_TYPE, pdu.contentType)
            put(Mms.SUBJECT, pdu.subject?.let(::toColumn))
            put(Mms.DATE_SENT, pdu.sentAt ?: 0)
            put(Mms.RETRIEVE_STATUS, Pdu.STATUS_OK)
            put(Mms.MESSAGE_SIZE, pdu.parts.sumOf { it.data.size.toLong() })
            put(Mms.TEXT_ONLY, if (isTextOnly(pdu.parts)) 1 else 0)
            putNull(Mms.STATUS)
            put(Mms.READ, 0)
            put(Mms.SEEN, 0)
        }
        check(resolver.update(uri, values, null, null) == 1) { "The MMS row is gone" }
    }

    /** Built among the drafts and then moved, so nobody sees or sends half a message. */
    fun insertOutgoing(to: List<String>, parts: List<MmsPart>, transactionId: String, now: Long, subscriptionId: Int): Long {
        val values = ContentValues().apply {
            put(Mms.MESSAGE_TYPE, Pdu.TYPE_SEND_REQ)
            put(Mms.MMS_VERSION, Pdu.VERSION_1_2)
            put(Mms.TRANSACTION_ID, transactionId)
            put(Mms.CONTENT_TYPE, Pdu.MULTIPART_RELATED)
            put(Mms.MESSAGE_CLASS, "personal")
            put(Mms.PRIORITY, Pdu.PRIORITY_NORMAL)
            put(Mms.DELIVERY_REPORT, Pdu.NO)
            put(Mms.READ_REPORT, Pdu.NO)
            put(Mms.MESSAGE_SIZE, parts.sumOf { it.data.size.toLong() })
            put(Mms.TEXT_ONLY, if (isTextOnly(parts)) 1 else 0)
            put(Mms.DATE, now)
            put(Mms.THREAD_ID, threadFor(to))
            put(Mms.SUBSCRIPTION_ID, subscriptionId)
            put(Mms.READ, 1)
            put(Mms.SEEN, 1)
        }
        val id = insert(Mms.Draft.CONTENT_URI, values)
        try {
            insertAddress(id, INSERT_ADDRESS, Pdu.FROM)
            to.forEach { insertAddress(id, it, Pdu.TO) }
            insertParts(id, parts)
            moveTo(id, Mms.MESSAGE_BOX_OUTBOX)
        } catch (e: Exception) {
            delete(id)
            throw e
        }
        return id
    }

    fun outgoing(row: Row): SendReq = SendReq(
        transactionId = row.transactionId ?: "T${row.id}",
        sentAt = row.date,
        to = addresses(row.id, Pdu.TO),
        parts = parts(row.id),
    )

    fun moveTo(id: Long, box: Int, extra: ContentValues.() -> Unit = {}) =
        update(id, ContentValues().apply { put(Mms.MESSAGE_BOX, box) }.apply(extra))

    fun setDownloadStatus(id: Long, status: Int) = update(id, ContentValues().apply { put(Mms.STATUS, status) })

    private fun update(id: Long, values: ContentValues) {
        resolver.update(uriOf(id), values, null, null)
    }

    fun delete(id: Long) {
        resolver.delete(uriOf(id), null, null)
    }

    private fun addresses(id: Long, type: Int): List<String> =
        resolver.query(uriOf(id).child("addr"), arrayOf(Mms.Addr.ADDRESS), "${Mms.Addr.TYPE} = ?", arrayOf("$type"), "_id")?.use {
            buildList { while (it.moveToNext()) it.getString(0)?.let(::add) }
        }.orEmpty()

    private fun insertAddress(id: Long, address: String, type: Int) {
        val values = ContentValues().apply {
            put(Mms.Addr.ADDRESS, address)
            put(Mms.Addr.CHARSET, MmsCharsets.UTF_8)
            put(Mms.Addr.TYPE, type)
        }
        resolver.insert(uriOf(id).child("addr"), values)
    }

    private fun insertParts(id: Long, parts: List<MmsPart>) {
        // The store names each file after the time and this name, so two equal names could share one file.
        val names = uniqueNames(parts.mapIndexed { index, part -> safeName(part.name ?: part.contentLocation, index, part.mime) })
        parts.forEachIndexed { index, part ->
            val text = if (part.mime == Pdu.TEXT_PLAIN || part.mime == Pdu.SMIL) part.text else null
            // A larger row does not fit in a cursor and would make the whole conversation unreadable.
            val inline = text != null && text.length <= MAX_INLINE_TEXT
            val values = ContentValues().apply {
                put(Mms.Part.CONTENT_TYPE, if (text == null || inline) part.mime else "application/octet-stream")
                put(Mms.Part.SEQ, if (part.mime == Pdu.SMIL) -1 else index)
                put(Mms.Part.NAME, names[index])
                put(Mms.Part.CONTENT_LOCATION, names[index])
                put(Mms.Part.CONTENT_ID, "<${part.contentId?.let(::toColumn) ?: names[index]}>")
                if (inline) {
                    put(Mms.Part.CHARSET, MmsCharsets.UTF_8)
                    put(Mms.Part.TEXT, text)
                } else {
                    put(Mms.Part.CHARSET, part.charset)
                }
            }
            val uri = resolver.insert(uriOf(id).child("part"), values) ?: throw IOException("Could not store a part")
            if (!inline) {
                (resolver.openOutputStream(uri) ?: throw IOException("Could not open a part")).use { it.write(part.data) }
            }
        }
    }

    private fun parts(id: Long): List<MmsPart> {
        val columns = arrayOf("_id", Mms.Part.CONTENT_TYPE, Mms.Part.TEXT, Mms.Part.NAME, Mms.Part.CONTENT_ID)
        return resolver.query(uriOf(id).child("part"), columns, null, null, "${Mms.Part.SEQ}, _id")?.use {
            buildList {
                while (it.moveToNext()) {
                    val mime = it.getString(1)
                    val inline = mime == Pdu.TEXT_PLAIN || mime == Pdu.SMIL
                    val data = if (inline) {
                        it.getString(2).orEmpty().toByteArray()
                    } else {
                        val uri = ContentUris.withAppendedId("content://mms/part".toUri(), it.getLong(0))
                        (resolver.openInputStream(uri) ?: throw IOException("Could not read a part")).use { input -> input.readBytes() }
                    }
                    val name = it.getString(3)
                    add(
                        MmsPart(
                            mime = mime,
                            data = data,
                            charset = if (inline) MmsCharsets.UTF_8 else null,
                            name = name,
                            contentId = it.getString(4)?.removeSurrounding("<", ">"),
                            contentLocation = name,
                        ),
                    )
                }
            }
        }.orEmpty()
    }

    private fun insert(uri: Uri, values: ContentValues): Long {
        val id = resolver.insert(uri, values)?.let(ContentUris::parseId) ?: 0
        // An app that is not the default SMS app gets a made-up row instead of an error.
        check(id > 0) { "The MMS store refused the message" }
        return id
    }

    private fun uriOf(id: Long): Uri = ContentUris.withAppendedId(Mms.CONTENT_URI, id)
    private fun Uri.child(name: String): Uri = Uri.withAppendedPath(this, name)

    private fun isTextOnly(parts: List<MmsPart>) = parts.all { it.mime == Pdu.TEXT_PLAIN || it.mime == Pdu.SMIL }

    companion object {
        /** Values of the status column of a notification, as in the original Android app. */
        const val DOWNLOADING = 0x81
        const val DOWNLOAD_FAILED = 0x82
        const val DOWNLOAD_REFUSED = 0x87

        private const val MAX_INLINE_TEXT = 100_000
        private const val UNKNOWN_SENDER = "\u02BCUNKNOWN_SENDER!\u02BC"
        private const val INSERT_ADDRESS = "insert-address-token"

        private val COLUMNS = arrayOf(
            Mms._ID, Mms.MESSAGE_TYPE, Mms.MESSAGE_BOX, Mms.THREAD_ID, Mms.SUBSCRIPTION_ID, Mms.CONTENT_LOCATION,
            Mms.TRANSACTION_ID, Mms.SUBJECT, Mms.DATE, Mms.EXPIRY, Mms.MESSAGE_SIZE, Mms.STATUS,
        )

        /** By convention this table keeps the raw bytes of a header, one per character. */
        fun toColumn(text: String): String = String(text.toByteArray(), Charsets.ISO_8859_1)
    }
}

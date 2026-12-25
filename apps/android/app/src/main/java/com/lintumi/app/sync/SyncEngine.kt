package com.lintumi.app.sync

import android.content.Context
import android.util.Log
import androidx.core.content.FileProvider
import com.lintumi.app.core.AppException
import com.lintumi.app.core.Attachment
import com.lintumi.app.core.Message
import com.lintumi.app.core.MessageKind
import com.lintumi.app.core.MessageStatus
import com.lintumi.app.core.SimLine
import com.lintumi.app.crypto.Crypto
import com.lintumi.app.crypto.KeyBundle
import com.lintumi.app.crypto.b64u
import com.lintumi.app.data.Api
import com.lintumi.app.data.ApiJson
import com.lintumi.app.data.CommandOut
import com.lintumi.app.data.CommandsOut
import com.lintumi.app.data.ContactIn
import com.lintumi.app.data.ContactsIn
import com.lintumi.app.data.LocalDb
import com.lintumi.app.data.MessageIn
import com.lintumi.app.data.MessagesIn
import com.lintumi.app.data.SecretStore
import com.lintumi.app.data.SimIn
import com.lintumi.app.data.SimsIn
import com.lintumi.app.data.StateIn
import com.lintumi.app.sms.Addresses
import com.lintumi.app.sms.Contacts
import com.lintumi.app.sms.SmsStore
import com.lintumi.app.sms.SystemMessageSender
import com.lintumi.app.sms.SystemSims
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.NonCancellable
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import java.io.File
import java.security.GeneralSecurityException
import java.security.MessageDigest

/** Unlike the API bodies, payloads spell out null: `from` and `sim` are always there. */
private val PayloadJson = Json { explicitNulls = true }

@Serializable data class AttachmentRef(val id: String, val mime: String, val name: String, val size: Long)
@Serializable data class MessagePayload(
    val addresses: List<String>, val from: String?, val body: String, val sim: Int?, val simId: String?,
    val commandId: String? = null, val attachments: List<AttachmentRef>? = null,
)
@Serializable data class ContactPayload(val address: String, val name: String)
@Serializable data class SimPayload(val slot: Int?, val label: String?, val carrier: String?, val number: String?, val color: String)
@Serializable data class SendPayload(
    val addresses: List<String>, val body: String = "", val sim: Int? = null, val simId: String? = null, val attachments: List<AttachmentRef>? = null,
)
@Serializable data class ReadPayload(val conversationId: String, val upTo: Long)
@Serializable data class DeletePayload(val messageIds: List<String>? = null, val conversationId: String? = null)

/** The contract only knows two slots. */
internal fun simPayload(line: SimLine) = SimPayload(line.slot?.takeIf { it in 1..2 }, line.label, line.carrier, line.number, line.color.wire)

/**
 * The command has moved on, or the server removed it: nobody waits for this report, so sync goes on. "accepted" is
 * different: it asks whether the text may still go out.
 */
internal fun isLateReport(state: String, code: String) = state != "accepted" && code in setOf("invalid_transition", "not_found")

/** Mirrors the phone's messages to the server, encrypted, and carries out what linked devices ask for. */
class SyncEngine(
    private val context: Context,
    private val api: Api,
    private val secrets: SecretStore,
    private val db: LocalDb,
    private val store: SmsStore,
    private val contacts: Contacts,
    private val addresses: Addresses,
    private val sender: SystemMessageSender,
    private val sims: SystemSims,
    private val historyDays: () -> Int,
    private val mayUpload: () -> Boolean,
) {
    // Commands do not wait for a long upload: a text typed on the web leaves at once.
    private val uploads = Mutex()
    private val commands = Mutex()

    suspend fun upload() = uploads.withLock {
        withContext(Dispatchers.IO) {
            val bundle = secrets.value.bundle ?: return@withContext
            if (!mayUpload()) return@withContext
            // Without the role the store may look empty, which would delete everything on the server.
            if (!store.isDefaultApp) return@withContext
            val cutoff = System.currentTimeMillis() - historyDays() * DAY
            val people = store.threadAddresses()
            val messages = store.sms("date >= ?", arrayOf("$cutoff")) + store.mms("date >= ?", arrayOf("${cutoff / 1000}"), people::get)
            // The role may have gone while reading.
            if (!store.isDefaultApp) return@withContext
            sims.refresh()
            // Before the texts, which name them.
            uploadSims(bundle)
            uploadContacts(bundle, messages)
            uploadMessages(bundle, messages.filter { it.download == null })
        }
    }

    private suspend fun uploadSims(bundle: KeyBundle) {
        val known = db.synced(SIM)
        val changed = sims.book.value.all.mapNotNull { line ->
            val payload = simPayload(line)
            val id = simId(bundle, line.subscriptionId)
            val hash = sha(bundle.epoch, payload)
            if (known[id]?.hash == hash) null else Triple(id, hash, payload)
        }
        for (batch in changed.chunked(SIMS_PER_BATCH)) {
            if (!mayUpload()) return
            val body = batch.map { (id, _, sim) ->
                SimIn(id, Crypto.seal(bundle, SIM, id, PayloadJson.encodeToString(SimPayload.serializer(), sim).toByteArray()))
            }
            try {
                api.run("PUT", "/sync/sims", SimsIn(body, emptyList()))
            } catch (failure: AppException) {
                // A server up to 0.3.0 has no such route. Not saved, so they go up once it does.
                if (failure.code != "not_found") throw failure
                return
            }
            db.saveSynced(SIM, batch.map { (id, hash, _) -> LocalDb.Synced(id, id, hash, 0) }, emptyList())
        }
    }

    private suspend fun uploadMessages(bundle: KeyBundle, messages: List<Message>) {
        val known = db.synced(MESSAGE)
        val lines = sims.book.value.all.associate { it.subscriptionId to simId(bundle, it.subscriptionId) }
        val commandOf = db.commands("row_key IS NOT NULL").associate { it.rowKey to it.id }
        val present = HashSet<String>()
        val changed = messages.mapNotNull { message ->
            val id = messageId(bundle, message)
            present += id
            val hash = hash(bundle, message, lines[message.subscriptionId])
            if (known[id]?.hash == hash) null else Triple(id, hash, message)
        }
        for (batch in batches(changed, BATCH, FILES_PER_BATCH) { (_, _, message) -> message.attachments.size }) {
            if (!mayUpload()) return
            val body = batch.map { (id, _, message) -> encrypt(bundle, id, message, lines[message.subscriptionId], commandOf[message.key]) }
            api.run("PUT", "/sync/messages", MessagesIn(body, emptyList()))
            db.saveSynced(MESSAGE, batch.map { (id, hash, message) -> LocalDb.Synced(id, message.key, hash, message.at) }, emptyList())
        }
        // Includes messages that are now older than the chosen history.
        for (batch in (known.keys - present).toList().chunked(BATCH)) {
            if (!mayUpload()) return
            api.run("PUT", "/sync/messages", MessagesIn(emptyList(), batch))
            db.saveSynced(MESSAGE, emptyList(), batch)
        }
    }

    private suspend fun encrypt(bundle: KeyBundle, id: String, message: Message, simId: String?, commandId: String?): MessageIn {
        val files = message.attachments.take(MAX_FILES).mapIndexedNotNull { index, file -> uploadFile(bundle, "$id|$index", file) }
        val payload = MessagePayload(
            message.addresses, message.from, message.body, message.simSlot, simId, commandId, files.takeIf { it.isNotEmpty() },
        )
        return MessageIn(
            id = id,
            conversationId = conversationId(bundle, message.addresses),
            direction = if (message.outgoing) "out" else "in",
            at = message.at,
            read = message.read,
            status = message.status.name.lowercase(),
            payload = Crypto.seal(bundle, MESSAGE, id, PayloadJson.encodeToString(MessagePayload.serializer(), payload).toByteArray()),
            attachments = files.map { it.id },
        )
    }

    private suspend fun uploadFile(bundle: KeyBundle, key: String, file: Attachment): AttachmentRef? {
        val id = Crypto.id(bundle, "att|$key")
        if (file.size > MAX_FILE) return null
        val bytes = runCatching { context.contentResolver.openInputStream(file.uri)?.use { it.readBytes() } }.getOrNull() ?: return null
        if (bytes.size > MAX_FILE) return null
        api.upload("/attachments/$id", Crypto.sealFile(bundle, id, bytes), bundle.epoch)
        return AttachmentRef(id, file.mime, file.name, bytes.size.toLong())
    }

    private suspend fun uploadContacts(bundle: KeyBundle, messages: List<Message>) {
        val known = db.synced(CONTACT)
        val present = HashSet<String>()
        val changed = messages.flatMap { it.addresses }.distinct().mapNotNull { address ->
            val name = contacts.lookup(address).name ?: return@mapNotNull null
            val id = Crypto.id(bundle, "contact|${addresses.normalize(address)}")
            if (!present.add(id)) return@mapNotNull null
            val hash = sha(bundle.epoch, address, name)
            if (known[id]?.hash == hash) null else Triple(id, hash, ContactPayload(address, name))
        }
        val gone = (known.keys - present).toList()
        for (batch in changed.chunked(BATCH)) {
            if (!mayUpload()) return
            val body = batch.map { (id, _, contact) ->
                ContactIn(id, Crypto.seal(bundle, CONTACT, id, PayloadJson.encodeToString(ContactPayload.serializer(), contact).toByteArray()))
            }
            api.run("PUT", "/sync/contacts", ContactsIn(body, emptyList()))
            db.saveSynced(CONTACT, batch.map { (id, hash, _) -> LocalDb.Synced(id, id, hash, 0) }, emptyList())
        }
        for (batch in gone.chunked(BATCH)) {
            if (!mayUpload()) return
            api.run("PUT", "/sync/contacts", ContactsIn(emptyList(), batch))
            db.saveSynced(CONTACT, emptyList(), batch)
        }
    }

    // --- Commands ---

    suspend fun runCommands() = commands.withLock {
        withContext(Dispatchers.IO) {
            val bundle = secrets.value.bundle ?: return@withContext
            for (command in api.get<CommandsOut>("/commands/pending").commands) {
                // Stopping halfway would leave a text that nobody knows whether it was sent.
                withContext(NonCancellable) { execute(bundle, command) }
                Log.i(TAG, "Command done ${System.currentTimeMillis() - command.createdAt} ms after it was made")
            }
            reportStates()
        }
    }

    private suspend fun execute(bundle: KeyBundle, command: CommandOut) {
        if (!db.begin(command.id)) {
            // Stopped between "started" and "stored": it may have gone out, so never send it again.
            if (db.command(command.id)?.state == "started") db.finish(command.id, "uncertain")
            return
        }
        if (command.expiresAt < System.currentTimeMillis()) return db.finish(command.id, "expired")
        if (!store.isDefaultApp) return db.finish(command.id, "failed", "not_default_app")
        val plain = try {
            Crypto.open(bundle, "command:${command.type}:${command.expiresAt}", command.id, command.payload).decodeToString()
        } catch (_: GeneralSecurityException) {
            return db.finish(command.id, "failed", "bad_payload")
        } catch (_: IllegalArgumentException) {
            return db.finish(command.id, "failed", "bad_payload")
        }
        try {
            report(command.id, "accepted")
            when (command.type) {
                "send" -> send(bundle, command.id, ApiJson.decodeFromString(SendPayload.serializer(), plain))
                "mark_read" -> {
                    val target = ApiJson.decodeFromString(ReadPayload.serializer(), plain)
                    threadOf(bundle, target.conversationId)?.let { store.markRead(it, target.upTo) }
                    db.finish(command.id, "sent")
                }
                "delete" -> {
                    delete(bundle, ApiJson.decodeFromString(DeletePayload.serializer(), plain))
                    db.finish(command.id, "sent")
                }
                else -> db.finish(command.id, "failed", "unknown_command")
            }
        } catch (error: AppException) {
            // Cancelled on the web, or the attachment could not be fetched. Nothing was sent.
            if (db.command(command.id)?.state == "started") db.finish(command.id, "failed", error.code)
        } catch (error: Exception) {
            Log.e(TAG, "Command failed: ${error.javaClass.simpleName}")
            if (db.command(command.id)?.state == "started") db.finish(command.id, "failed", "phone_error")
        }
    }

    private suspend fun send(bundle: KeyBundle, commandId: String, payload: SendPayload) {
        sims.refresh()
        val lines = sims.book.value.inPhone
        val line = if (payload.simId == null) {
            lines.find { it.slot == payload.sim }
        } else {
            lines.find { simId(bundle, it.subscriptionId) == payload.simId } ?: throw AppException("sim_missing")
        }
        val files = payload.attachments.orEmpty().map { ref ->
            val (epoch, sealed) = api.download("/attachments/${ref.id}")
            val folder = File(context.cacheDir, "outgoing").apply { mkdirs() }
            val file = File(folder, ref.id.filter { it.isLetterOrDigit() || it == '-' || it == '_' })
            file.writeBytes(Crypto.openFile(bundle, epoch, ref.id, sealed))
            Attachment(FileProvider.getUriForFile(context, "${context.packageName}.files", file), ref.mime, ref.name, file.length())
        }
        sender.send(payload.addresses, payload.body, line?.subscriptionId, files) { kind, row -> db.attach(commandId, "${kind.wire}:$row") }
    }

    private fun threadOf(bundle: KeyBundle, conversationId: String): Long? =
        store.threadAddresses().entries.firstOrNull { conversationId(bundle, it.value) == conversationId }?.key

    private fun delete(bundle: KeyBundle, target: DeletePayload) {
        target.conversationId?.let { id -> threadOf(bundle, id)?.let(store::deleteThread) }
        val known = db.synced(MESSAGE)
        for (id in target.messageIds.orEmpty()) {
            val (kind, row) = known[id]?.rowKey?.split(':') ?: continue
            store.delete(MessageKind.entries.first { it.wire == kind }, row.toLong())
        }
    }

    /** Tells the server how each command stands now. Safe to repeat. */
    suspend fun reportStates() {
        val bundle = secrets.value.bundle ?: return
        for (command in db.commands("reported IS NULL OR reported NOT IN ('delivered', 'failed', 'expired', 'uncertain')")) {
            var messageId: String? = null
            val state = if (command.rowKey == null) command.state else {
                if (!store.isDefaultApp) continue
                val (kind, row) = command.rowKey.split(':')
                val message = store.message(MessageKind.entries.first { it.wire == kind }, row.toLong()) ?: continue
                messageId = messageId(bundle, message)
                when (message.status) {
                    MessageStatus.Sent -> "sent"
                    MessageStatus.Delivered -> "delivered"
                    MessageStatus.Failed -> "failed"
                    else -> continue
                }
            }
            if (state == "started" || state == command.reported) continue
            if (state == "delivered" && command.reported != "sent") report(command.id, "sent", null, messageId)
            report(command.id, state, command.error, messageId)
        }
    }

    private suspend fun report(id: String, state: String, error: String? = null, messageId: String? = null) {
        try {
            api.run("POST", "/commands/$id/state", StateIn(state, error, messageId))
        } catch (failure: AppException) {
            if (!isLateReport(state, failure.code)) throw failure
        }
        db.reported(id, state)
    }

    // --- Ids ---

    private fun conversationId(bundle: KeyBundle, who: List<String>) =
        Crypto.id(bundle, Crypto.conversationText(who.map(addresses::normalize)))

    private fun messageId(bundle: KeyBundle, message: Message) =
        Crypto.id(bundle, "msg|${secrets.value.installId}|${message.kind.wire}|${message.rowId}")

    private fun simId(bundle: KeyBundle, subscriptionId: Int) = Crypto.id(bundle, Crypto.simText(secrets.value.installId, subscriptionId))

    private fun hash(bundle: KeyBundle, message: Message, simId: String?) = sha(
        PAYLOAD_VERSION, bundle.epoch, message.at, message.read, message.status, message.simSlot, simId, message.body, message.from, message.addresses, message.attachments.size,
    )

    private fun sha(vararg parts: Any?) =
        MessageDigest.getInstance("SHA-256").digest(parts.joinToString("\u0000").toByteArray()).copyOf(12).b64u()

    private companion object {
        const val TAG = "lintumi"
        const val MESSAGE = "message"
        const val CONTACT = "contact"
        const val SIM = "sim"
        const val BATCH = 200
        const val SIMS_PER_BATCH = 50
        /** The server takes 120 uploads a minute. */
        const val FILES_PER_BATCH = 20
        /** Raise it when the payload changes, so everything is sent again. */
        const val PAYLOAD_VERSION = 4
        const val DAY = 86_400_000L
        const val MAX_FILE = 5 * 1024 * 1024 - 64
        /** The most the server takes for one message. */
        const val MAX_FILES = 100
    }
}

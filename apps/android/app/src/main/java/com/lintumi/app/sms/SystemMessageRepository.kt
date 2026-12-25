package com.lintumi.app.sms

import android.Manifest
import android.annotation.SuppressLint
import android.content.Context
import android.content.pm.PackageManager
import android.database.ContentObserver
import android.provider.Telephony.Mms
import android.provider.Telephony.MmsSms
import android.provider.Telephony.Sms
import android.provider.Telephony.Threads
import android.telephony.SubscriptionManager
import com.lintumi.app.core.ContactHit
import com.lintumi.app.core.Conversation
import com.lintumi.app.core.Message
import com.lintumi.app.core.MessageRepository
import com.lintumi.app.core.Sim
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.FlowPreview
import kotlinx.coroutines.channels.awaitClose
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.callbackFlow
import kotlinx.coroutines.flow.conflate
import kotlinx.coroutines.flow.debounce
import kotlinx.coroutines.flow.flowOn
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.merge
import kotlinx.coroutines.flow.onStart
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.withContext

class SystemMessageRepository(
    private val context: Context,
    private val store: SmsStore,
    private val contacts: Contacts,
    private val addresses: Addresses,
    private val notifications: Notifications,
    scope: CoroutineScope,
    /** Something changed here, also with the app closed: linked devices should know. */
    private val onChanged: () -> Unit,
) : MessageRepository {
    private val nudges = MutableSharedFlow<Unit>(extraBufferCapacity = 1)

    /** For changes the system does not announce, such as a permission that was just granted. */
    fun nudge() { nudges.tryEmit(Unit) }

    @OptIn(FlowPreview::class)
    val changes: Flow<Unit> = merge(
        nudges,
        callbackFlow {
            val observer = object : ContentObserver(null) {
                override fun onChange(selfChange: Boolean) { trySend(Unit) }
            }
            // Vendors do not all notify the combined address, so watch the three of them.
            for (uri in listOf(MmsSms.CONTENT_URI, Sms.CONTENT_URI, Mms.CONTENT_URI)) {
                context.contentResolver.registerContentObserver(uri, true, observer)
            }
            awaitClose { context.contentResolver.unregisterContentObserver(observer) }
        },
    ).debounce(120).conflate()

    /** Texts are only read as the SMS app. The permission can outlive the role. */
    private fun readable() =
        store.isDefaultApp && context.checkSelfPermission(Manifest.permission.READ_SMS) == PackageManager.PERMISSION_GRANTED

    // One list for the whole app, kept after the last screen leaves: a screen that opens shows it at once, while it is read again.
    override val conversations: StateFlow<List<Conversation>?> =
        changes.onStart { emit(Unit) }.map { if (readable()) loadConversations() else emptyList() }.flowOn(Dispatchers.IO)
            .stateIn(scope, SharingStarted.WhileSubscribed(5_000), null)

    override fun messages(threadId: Long): Flow<List<Message>> =
        changes.onStart { emit(Unit) }.map { if (readable()) thread(threadId) else emptyList() }.flowOn(Dispatchers.IO)

    private fun thread(threadId: Long): List<Message> {
        val people = store.threadAddresses()
        val args = arrayOf("$threadId")
        return (store.sms("${Sms.THREAD_ID} = ?", args) + store.mms("${Mms.THREAD_ID} = ?", args, people::get)).sortedBy { it.at }
    }

    private fun loadConversations(): List<Conversation> {
        val people = store.threadAddresses()
        val threads = store.heads().threads()
        val messages = store.messages(threads.map { it.last }, people::get).associateBy { it.kind to it.rowId }
        return threads.mapNotNull { (head, unread) ->
            val last = messages[head.kind to head.rowId] ?: return@mapNotNull null
            toConversation(head.threadId, people[head.threadId]?.takeIf { it.isNotEmpty() } ?: last.addresses, last, unread)
        }
    }

    private fun toConversation(threadId: Long, who: List<String>, last: Message, unread: Int): Conversation {
        val entries = who.map { it to contacts.lookup(it) }
        return Conversation(
            threadId = threadId,
            addresses = who,
            title = entries.joinToString { (address, contact) -> contact.name ?: addresses.display(address) },
            photo = entries.singleOrNull()?.second?.photo,
            last = last,
            unread = unread,
            canReply = who.isNotEmpty() && who.all(Addresses::canReply),
            canCall = who.size == 1 && Addresses.canCall(who[0]),
        )
    }

    override suspend fun conversation(threadId: Long): Conversation? = withContext(Dispatchers.IO) {
        if (!readable()) return@withContext null
        val messages = thread(threadId)
        val last = messages.lastOrNull() ?: return@withContext null
        toConversation(threadId, store.threadAddresses()[threadId]?.takeIf { it.isNotEmpty() } ?: last.addresses, last, messages.count { !it.read && !it.outgoing })
    }

    override suspend fun threadFor(addresses: List<String>): Long =
        withContext(Dispatchers.IO) { Threads.getOrCreateThreadId(context, addresses.toSet()) }

    override suspend fun markRead(threadId: Long): Unit = withContext(Dispatchers.IO) {
        notifications.cancel(threadId)
        if (!store.isDefaultApp) return@withContext
        store.markRead(threadId)
        onChanged()
    }

    override suspend fun deleteThread(threadId: Long): Unit = withContext(Dispatchers.IO) {
        store.deleteThread(threadId)
        notifications.cancel(threadId)
        onChanged()
    }

    override suspend fun deleteMessage(message: Message): Unit = withContext(Dispatchers.IO) {
        store.delete(message.kind, message.rowId)
        onChanged()
    }

    override suspend fun search(text: String): List<Message> = withContext(Dispatchers.IO) {
        if (text.isBlank() || !readable()) return@withContext emptyList()
        val escaped = text.trim().replace("\\", "\\\\").replace("%", "\\%").replace("_", "\\_")
        store.sms("${Sms.BODY} LIKE ? ESCAPE '\\'", arrayOf("%$escaped%"), limit = 200)
    }

    override suspend fun contacts(text: String): List<ContactHit> = withContext(Dispatchers.IO) {
        if (store.isDefaultApp) contacts.search(text) else emptyList()
    }

    @SuppressLint("MissingPermission")
    override fun sims(): List<Sim> {
        if (context.checkSelfPermission(Manifest.permission.READ_PHONE_STATE) != PackageManager.PERMISSION_GRANTED) return emptyList()
        return context.getSystemService(SubscriptionManager::class.java).activeSubscriptionInfoList.orEmpty()
            .map { Sim(it.simSlotIndex + 1, it.subscriptionId, it.displayName?.toString().orEmpty()) }
            .sortedBy { it.slot }
    }
}

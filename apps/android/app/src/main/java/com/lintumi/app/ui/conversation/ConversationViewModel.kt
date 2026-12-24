package com.lintumi.app.ui.conversation

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.lintumi.app.R
import com.lintumi.app.core.Attachment
import com.lintumi.app.core.Conversation
import com.lintumi.app.core.Message
import com.lintumi.app.core.Services
import com.lintumi.app.core.Sim
import com.lintumi.app.ui.DraftStore
import com.lintumi.app.ui.runCatchingApp
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.NonCancellable
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

class ConversationViewModel(
    private val services: Services,
    private val drafts: DraftStore,
    private val threadId: Long,
    private val given: List<String>,
    body: String,
) : ViewModel() {
    val messages: StateFlow<List<Message>?> =
        services.messages.messages(threadId).stateIn(viewModelScope, SharingStarted.WhileSubscribed(5_000), null)

    /** Null while loading, and for a conversation that has no messages yet. */
    val conversation: StateFlow<Conversation?> = services.messages.conversations
        .map(::pick)
        .stateIn(viewModelScope, SharingStarted.WhileSubscribed(5_000), pick(services.messages.conversations.value))

    var text by mutableStateOf(drafts[threadId])
        private set
    val attachments = mutableStateListOf<Attachment>()
    var sims by mutableStateOf(emptyList<Sim>())
        private set
    var pickedSim by mutableStateOf<Int?>(null)
        private set
    var error by mutableStateOf<Int?>(null)
        private set
    /** Name of the only person in a new conversation. */
    var contactName by mutableStateOf<String?>(null)
        private set

    init {
        // The body stays in the route after the process is restored, so it must not be added twice.
        if (body.isNotBlank() && body !in text) type(if (text.isBlank()) body else "$text $body")
        viewModelScope.launch {
            runCatchingApp { sims = withContext(Dispatchers.IO) { services.messages.sims() } }
            val address = given.singleOrNull() ?: return@launch
            runCatchingApp { contactName = services.messages.contacts(address).firstOrNull()?.name }
        }
    }

    private fun pick(list: List<Conversation>?) = list?.find { it.threadId == threadId }

    fun type(value: String) {
        text = value
        drafts[threadId] = value
    }

    /** The SIM picked here, else the one last used in this conversation, else the phone's choice. */
    fun simSlot(lastUsed: Int?, defaultSubscription: Int): Int? {
        if (sims.size < 2) return null
        val sim = sims.find { it.slot == (pickedSim ?: lastUsed) }
            ?: sims.find { it.subscriptionId == defaultSubscription }
            ?: sims.first()
        return sim.slot
    }

    fun nextSim(current: Int?) {
        val index = sims.indexOfFirst { it.slot == current }
        pickedSim = sims[(index + 1) % sims.size].slot
    }

    fun addresses(): List<String> = conversation.value?.addresses
        ?: given.ifEmpty { messages.value?.firstOrNull()?.addresses.orEmpty() }

    fun send(simSlot: Int?) {
        val to = addresses()
        val body = text.trim()
        val files = attachments.toList()
        if (to.isEmpty() || (body.isEmpty() && files.isEmpty())) return
        // Cleared first, so a second tap has nothing left to send.
        type("")
        attachments.clear()
        error = null
        viewModelScope.launch {
            val failure = withContext(NonCancellable) { runCatchingApp(R.string.send_failed) { services.sender.send(to, body, simSlot, files) } }
            if (failure != null) {
                error = failure
                if (text.isBlank()) type(body)
                attachments.addAll(0, files)
            }
        }
    }

    /** Sends a failed message again, or downloads one that did not arrive. */
    fun retry(message: Message) =
        act(if (message.outgoing) R.string.send_failed else R.string.error_unknown) { services.sender.retry(message) }
    fun delete(message: Message) = act { services.messages.deleteMessage(message) }
    fun markRead() = act(quiet = true) { services.messages.markRead(threadId) }

    fun deleteThread(onDone: () -> Unit) = act {
        services.messages.deleteThread(threadId)
        type("")
        onDone()
    }

    private fun act(fallback: Int = R.string.error_unknown, quiet: Boolean = false, block: suspend () -> Unit) {
        if (!quiet) error = null
        viewModelScope.launch {
            val failure = withContext(NonCancellable) { runCatchingApp(fallback, block) }
            if (failure != null && !quiet) error = failure
        }
    }
}

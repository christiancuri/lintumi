package com.lintumi.app.preview

import android.content.Context
import com.lintumi.app.core.AccountState
import com.lintumi.app.core.AppException
import com.lintumi.app.core.AppSettings
import com.lintumi.app.core.Attachment
import com.lintumi.app.core.Consent
import com.lintumi.app.core.Conversation
import com.lintumi.app.core.Download
import com.lintumi.app.core.LinkedDevice
import com.lintumi.app.core.Message
import com.lintumi.app.core.MessageKind
import com.lintumi.app.core.MessageRepository
import com.lintumi.app.core.MessageSender
import com.lintumi.app.core.MessageStatus
import com.lintumi.app.core.PairingRequest
import com.lintumi.app.core.RemoteAccess
import com.lintumi.app.core.Services
import com.lintumi.app.core.SettingsRepository
import com.lintumi.app.core.SimBook
import com.lintumi.app.core.SimColor
import com.lintumi.app.core.SimRepository
import com.lintumi.app.core.ThemeMode
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.flow.update

internal class FakeServices(
    context: Context, portuguese: Boolean, theme: ThemeMode, signedIn: Boolean, setupDone: Boolean, consent: Consent,
    /** "two", "one", or "gone" for a first line that was taken out. */
    sims: String,
) : Services {
    private val now = System.currentTimeMillis()
    private val data = FakeData(now, portuguese, FakePicture.create(context))
    private val store = MutableStateFlow(data.messages)

    override val messages: MessageRepository = object : MessageRepository {
        override val conversations: StateFlow<List<Conversation>?> = store.map { all ->
            all.map { it.threadId }.distinct().mapNotNull { data.conversation(it, all) }.sortedByDescending { it.last.at }
        }.stateIn(CoroutineScope(Dispatchers.Default), SharingStarted.Eagerly, null)
        override fun messages(threadId: Long) = store.map { all -> all.filter { it.threadId == threadId }.sortedBy { it.at } }
        override suspend fun conversation(threadId: Long) = data.conversation(threadId, store.value)
        override suspend fun threadFor(addresses: List<String>) =
            data.threadFor(addresses) ?: store.value.find { it.addresses.toSet() == addresses.toSet() }?.threadId ?: data.newId()
        override suspend fun markRead(threadId: Long) = store.update { all ->
            all.map { if (it.threadId == threadId) it.copy(read = true) else it }
        }
        override suspend fun deleteThread(threadId: Long) = store.update { all -> all.filter { it.threadId != threadId } }
        override suspend fun deleteMessage(message: Message) = store.update { all -> all.filter { it.key != message.key } }
        override suspend fun search(text: String) =
            store.value.filter { it.body.contains(text, ignoreCase = true) }.sortedByDescending { it.at }
        override suspend fun contacts(text: String) =
            data.contacts.filter { it.name.contains(text, ignoreCase = true) || it.address == text }.sortedBy { it.name }
    }

    override val sims: SimRepository = object : SimRepository {
        override val book = MutableStateFlow(
            SimBook(
                when (sims) {
                    "one" -> data.lines.take(1)
                    "gone" -> data.lines.map { if (it.slot == 1) it.copy(slot = null) else it }
                    else -> data.lines
                },
            ),
        )
        override suspend fun edit(subscriptionId: Int, label: String?, number: String?, color: SimColor) = book.update { old ->
            SimBook(old.all.map { if (it.subscriptionId == subscriptionId) it.copy(label = label, typedNumber = number, color = color) else it })
        }
    }

    override val sender: MessageSender = object : MessageSender {
        override suspend fun send(addresses: List<String>, body: String, subscriptionId: Int?, attachments: List<Attachment>): Message {
            val kind = if (attachments.isEmpty() && addresses.size == 1) MessageKind.Sms else MessageKind.Mms
            val message = Message(
                kind, data.newId(), messages.threadFor(addresses), addresses, null, body,
                System.currentTimeMillis(), MessageStatus.Pending, true, subscriptionId, attachments, subscriptionId = subscriptionId,
            )
            store.update { it + message }
            deliver(message)
            return message
        }

        override suspend fun retry(message: Message, subscriptionId: Int?) {
            if (!message.outgoing) return download(message)
            val line = subscriptionId ?: message.subscriptionId
            store.update { all -> all.map { if (it.key == message.key) it.copy(simSlot = line, subscriptionId = line) else it } }
            deliver(message)
        }

        private suspend fun download(message: Message) {
            fun set(change: (Message) -> Message) = store.update { all -> all.map { if (it.key == message.key) change(it) else it } }
            set { it.copy(download = Download.Running) }
            delay(1_500)
            set { it.copy(download = null, body = "OK") }
        }

        private suspend fun deliver(message: Message) {
            for (status in listOf(MessageStatus.Pending, MessageStatus.Sent, MessageStatus.Delivered)) {
                store.update { all -> all.map { if (it.key == message.key) it.copy(status = status) else it } }
                delay(900)
            }
        }
    }

    override val settings: SettingsRepository = object : SettingsRepository {
        override val settings = MutableStateFlow(AppSettings(theme, setupDone, serverUrl = "http://localhost:3100", consent = consent))
        override suspend fun update(change: (AppSettings) -> AppSettings) = settings.update(change)
    }

    override val remote: RemoteAccess = object : RemoteAccess {
        private val all = listOf(
            LinkedDevice("phone", "android", "Preview phone", now, true),
            LinkedDevice("mac", "macos", "MacBook Pro", now, false),
            LinkedDevice("windows", "windows", "Office PC", now - 3 * 3_600_000L, false),
            LinkedDevice("chrome", "web", "Chrome on macOS", now - 12 * 60_000L, false),
            LinkedDevice("firefox", "web", "Firefox on Windows", now - 5 * 86_400_000L, false),
        )
        override val account = MutableStateFlow(if (signedIn) AccountState.SignedIn("marina@example.com") else AccountState.SignedOut)
        override val devices = MutableStateFlow(if (signedIn) all else emptyList())
        override val lastSyncAt = MutableStateFlow<Long?>(if (signedIn) now - 3 * 60_000L else null)

        /** Any password works, except "wrong-password", which shows the error. */
        override suspend fun register(email: String, password: String) = login(email, password)
        override suspend fun login(email: String, password: String) {
            delay(700)
            check(password)
            account.value = AccountState.SignedIn(email)
            devices.value = all.take(1)
        }
        override suspend fun continueWithGoogle(idToken: String) {
            delay(700)
            account.value = AccountState.SignedIn("marina@example.com", google = true)
            devices.value = all.take(1)
        }
        override suspend fun signOut() {
            account.value = AccountState.SignedOut
            devices.value = emptyList()
            lastSyncAt.value = null
        }
        override suspend fun deleteAccount(password: String) {
            delay(700)
            check(password)
            signOut()
        }
        override suspend fun deleteGoogleAccount(idToken: String) {
            delay(700)
            signOut()
        }
        override suspend fun refreshDevices() = Unit
        override suspend fun readPairing(qr: String): PairingRequest {
            if (!qr.startsWith("lintumi://link")) throw AppException("bad_qr")
            return PairingRequest("pairing", "Safari on macOS", "web", "", "")
        }
        override suspend fun approve(request: PairingRequest) =
            devices.update { it + LinkedDevice(request.id, request.kind, request.name, System.currentTimeMillis(), false) }
        override suspend fun unlink(deviceId: String) = devices.update { list -> list.filter { it.id != deviceId } }
        override suspend fun syncNow() {
            delay(700)
            lastSyncAt.value = System.currentTimeMillis()
        }
        private fun check(password: String) {
            if (password == "wrong-password") throw AppException("invalid_credentials")
        }
    }
}

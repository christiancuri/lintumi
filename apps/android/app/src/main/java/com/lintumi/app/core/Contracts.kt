package com.lintumi.app.core

import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.StateFlow

/** Reads and changes the system SMS/MMS store, which is the source of truth on the phone. */
interface MessageRepository {
    /** Null until the first read. After that the last known list is always there, so no screen starts empty. */
    val conversations: StateFlow<List<Conversation>?>
    fun messages(threadId: Long): Flow<List<Message>>
    suspend fun conversation(threadId: Long): Conversation?
    suspend fun threadFor(addresses: List<String>): Long
    suspend fun markRead(threadId: Long)
    suspend fun deleteThread(threadId: Long)
    suspend fun deleteMessage(message: Message)
    suspend fun search(text: String): List<Message>
    suspend fun contacts(text: String): List<ContactHit>
}

/** The lines this phone has now and has had. */
interface SimRepository {
    val book: StateFlow<SimBook>
    /** What the user says about a line. Null takes the SIM's own answer. */
    suspend fun edit(subscriptionId: Int, label: String?, number: String?, color: SimColor)
}

interface MessageSender {
    /**
     * Stores the message first, then sends it. Uses MMS for attachments and groups. Without a [subscriptionId] the phone chooses
     * the SIM; one that is not in the phone throws "sim_missing" before anything is stored.
     */
    suspend fun send(addresses: List<String>, body: String, subscriptionId: Int?, attachments: List<Attachment> = emptyList()): Message
    /** The same message goes again, with its attachments: by the line it used, or by [subscriptionId]. */
    suspend fun retry(message: Message, subscriptionId: Int? = null)
}

sealed interface AccountState {
    data object Loading : AccountState
    data object SignedOut : AccountState
    /** An account of [google] has no password. */
    data class SignedIn(val email: String, val google: Boolean = false) : AccountState
}

data class LinkedDevice(val id: String, val kind: String, val name: String, val lastSeenAt: Long?, val current: Boolean)
data class PairingRequest(val id: String, val name: String, val kind: String, val publicKey: String, val secret: String)

/** [code] is an error code from docs/api.md, or one of the app: "network", "bad_qr", "google_failed", "google_no_account", "sim_missing". The UI translates it. */
class AppException(val code: String) : Exception(code)

/** Account, linked devices and sync. Functions throw [AppException]. */
interface RemoteAccess {
    val account: StateFlow<AccountState>
    val devices: StateFlow<List<LinkedDevice>>
    val lastSyncAt: StateFlow<Long?>
    suspend fun register(email: String, password: String)
    suspend fun login(email: String, password: String)
    /** Signs in, or creates the account at the first time. */
    suspend fun continueWithGoogle(idToken: String)
    suspend fun signOut()
    suspend fun deleteAccount(password: String)
    suspend fun deleteGoogleAccount(idToken: String)
    suspend fun refreshDevices()
    /** Parses the QR text and asks the server who is asking. */
    suspend fun readPairing(qr: String): PairingRequest
    suspend fun approve(request: PairingRequest)
    suspend fun unlink(deviceId: String)
    suspend fun syncNow()
}

enum class ThemeMode { System, Light, Dark }
enum class Language(val tag: String?) { System(null), English("en"), Portuguese("pt-BR") }

/** Raise it when the consent screen says something new, so everyone is asked again. */
const val CONSENT_VERSION = 2

/** The answer on the consent screen, and the version of the text it was given to. 0 is no answer. */
data class Consent(val version: Int = 0, val agreed: Boolean = false) {
    val answered: Boolean get() = version == CONSENT_VERSION
    val given: Boolean get() = answered && agreed

    companion object {
        fun answer(agreed: Boolean) = Consent(CONSENT_VERSION, agreed)
    }
}

data class AppSettings(
    val theme: ThemeMode = ThemeMode.System,
    val setupDone: Boolean = false,
    val historyDays: Int = 90,
    val serverUrl: String = "",
    val consent: Consent = Consent(),
)

interface SettingsRepository {
    val settings: StateFlow<AppSettings>
    suspend fun update(change: (AppSettings) -> AppSettings)
}

/** Everything the UI needs. Provided through LocalServices. */
interface Services {
    val messages: MessageRepository
    val sims: SimRepository
    val sender: MessageSender
    val remote: RemoteAccess
    val settings: SettingsRepository
}

/** Implemented in the mms package, used by the sms package. */
interface MmsTransport {
    /** Called for WAP_PUSH_DELIVER with the raw PDU. Must store the notification before downloading. */
    suspend fun onPush(pdu: ByteArray, subscriptionId: Int)
    /** Writes the MMS to the outbox, starts sending, returns its row id in content://mms. */
    suspend fun send(addresses: List<String>, body: String, subscriptionId: Int, attachments: List<Attachment>): Long
    suspend fun retry(rowId: Long, subscriptionId: Int)
}

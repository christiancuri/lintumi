package com.lintumi.app.sync

import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.serialization.Serializable

/** Where the address that wakes this phone up comes from. */
interface TokenSource {
    /** False without Google Play services, or in a build without the Firebase file. */
    val available: Boolean
    suspend fun token(): String
    suspend fun delete()
}

@Serializable
data class PushState(
    /** A token may exist, and must be deleted when nothing may wake the phone any more. */
    val on: Boolean = false,
    /** The token the server has. */
    val token: String? = null,
)

/** Keeps the server's way to wake this phone in line with the gate. Safe to repeat: what fails is tried at the next sync. */
class Push(
    private val source: TokenSource,
    private val open: () -> Boolean,
    private val read: () -> PushState,
    private val write: (PushState) -> Unit,
    private val send: suspend (String) -> Unit,
) {
    private val lock = Mutex()

    /** [lost] is a token that was sent, and that the server says it does not have. */
    suspend fun settle(lost: String? = null) = lock.withLock {
        if (!source.available) return@withLock
        if (!open()) {
            if (read().on) {
                source.delete()
                write(PushState())
            }
            return@withLock
        }
        if (lost != null && read().token == lost) {
            // The server drops a token that Google refuses, so the same one would not work again.
            source.delete()
            write(PushState(on = true))
        }
        if (!read().on) write(PushState(on = true))
        val token = source.token()
        if (token != read().token) {
            send(token)
            write(PushState(on = true, token))
        }
    }
}

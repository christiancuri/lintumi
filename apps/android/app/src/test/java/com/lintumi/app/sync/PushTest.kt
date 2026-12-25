package com.lintumi.app.sync

import com.lintumi.app.core.AppException
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
import org.junit.Test

class PushTest {
    private class Tokens(override var available: Boolean = true) : TokenSource {
        var made = 1
        var deleted = 0
        var offline = false
        override suspend fun token(): String = if (offline) throw AppException("network") else "token$made"
        override suspend fun delete() {
            if (offline) throw AppException("network")
            deleted++
            made++
        }
    }

    private val tokens = Tokens()
    private val sent = mutableListOf<String>()
    private var open = false
    private var serverDown = false
    private var state = PushState()
    private val push = Push(tokens, { open }, { state }, { state = it }, { if (serverDown) throw AppException("network") else sent += it })

    @Test
    fun `no token is made until the gate opens, and one is sent once`() = runTest {
        push.settle()
        assertEquals(PushState(), state)
        open = true
        repeat(3) { push.settle() }
        assertEquals(listOf("token1"), sent)
        assertEquals(PushState(on = true, "token1"), state)
    }

    @Test
    fun `a new token is sent, and one the server did not get is sent again`() = runTest {
        open = true
        serverDown = true
        assertThrows(AppException::class.java) { kotlinx.coroutines.runBlocking { push.settle() } }
        // Not sent yet, but it may exist, so it would be deleted.
        assertEquals(PushState(on = true), state)
        serverDown = false
        push.settle()
        tokens.made = 5
        push.settle()
        assertEquals(listOf("token1", "token5"), sent)
    }

    @Test
    fun `the token is deleted when the gate closes, also when the first try fails`() = runTest {
        open = true
        push.settle()
        open = false
        tokens.offline = true
        assertThrows(AppException::class.java) { kotlinx.coroutines.runBlocking { push.settle() } }
        assertEquals(true, state.on)
        tokens.offline = false
        repeat(2) { push.settle() }
        assertEquals(1, tokens.deleted)
        assertEquals(PushState(), state)
    }

    @Test
    fun `a token the server dropped is replaced`() = runTest {
        open = true
        push.settle()
        // The second answer is older than the new token.
        repeat(2) { push.settle(lost = "token1") }
        assertEquals(listOf("token1", "token2"), sent)
        assertEquals(1, tokens.deleted)
    }

    @Test
    fun `a phone without Google Play services goes on without it`() = runTest {
        open = true
        tokens.available = false
        push.settle()
        assertEquals(PushState(), state)
        assertEquals(emptyList<String>(), sent)
    }
}

package com.lintumi.app.sync

import org.junit.Assert.assertEquals
import org.junit.Test

class SyncGateTest {
    private val ready = SyncGate(signedIn = true, consented = true, linked = true)

    @Test
    fun `texts go up only with an account, a yes and a linked device`() {
        assertEquals(true, ready.open)
        assertEquals(false, ready.copy(signedIn = false).open)
        assertEquals(false, ready.copy(consented = false).open)
        assertEquals(false, ready.copy(linked = false).open)
    }

    @Test
    fun `until the server says whether a device is linked, only the question is pending`() {
        val unknown = ready.copy(linked = null)
        assertEquals(false, unknown.open)
        assertEquals(true, unknown.pending)
    }

    @Test
    fun `nothing runs in the background without a yes or after the last device is gone`() {
        assertEquals(false, ready.copy(consented = false).pending)
        assertEquals(false, ready.copy(consented = false, linked = null).pending)
        assertEquals(false, ready.copy(linked = false).pending)
        assertEquals(false, ready.copy(signedIn = false, unfinished = true).pending)
    }

    @Test
    fun `new keys still go out after the last device is unlinked, and open nothing`() {
        val gate = ready.copy(linked = false, unfinished = true)
        assertEquals(true, gate.pending)
        assertEquals(false, gate.open)
    }
}

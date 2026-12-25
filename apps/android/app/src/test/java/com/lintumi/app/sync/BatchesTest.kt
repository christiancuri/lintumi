package com.lintumi.app.sync

import org.junit.Assert.assertEquals
import org.junit.Test

class BatchesTest {
    private fun split(vararg files: Int) = batches(files.toList(), maxItems = 200, maxFiles = 20) { it }

    @Test
    fun `texts without files fill whole batches`() {
        assertEquals(listOf(200, 200, 50), split(*IntArray(450)).map { it.size })
    }

    @Test
    fun `messages with files go in small batches`() {
        assertEquals(listOf(20, 20, 10), split(*IntArray(50) { 1 }).map { it.size })
        assertEquals(listOf(listOf(12, 8), listOf(5, 0, 0)), split(12, 8, 5, 0, 0))
    }

    @Test
    fun `a message with more files than a batch takes goes with no other files`() {
        assertEquals(listOf(listOf(3), listOf(100, 0), listOf(1)), split(3, 100, 0, 1))
    }

    @Test
    fun `nothing is lost and the order stays`() {
        val files = List(1_000) { it % 7 }
        assertEquals(files, split(*files.toIntArray()).flatten())
        assertEquals(emptyList<List<Int>>(), split())
    }

    @Test
    fun `a report for a command that is gone does not stop sync`() {
        assertEquals(true, isLateReport("delivered", "not_found"))
        assertEquals(true, isLateReport("sent", "invalid_transition"))
        assertEquals(false, isLateReport("accepted", "not_found"))
        assertEquals(false, isLateReport("sent", "network"))
    }
}

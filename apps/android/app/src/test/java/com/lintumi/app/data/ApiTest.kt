package com.lintumi.app.data

import org.junit.Assert.assertEquals
import org.junit.Test

class ApiTest {
    @Test
    fun `a device of a kind this version does not know is still listed`() {
        val json = """{"devices":[{"id":"a","kind":"windows","name":"PC","current":false},{"id":"b","kind":"new","name":"Other","extra":1}],"epoch":1}"""
        assertEquals(listOf("windows", "new"), ApiJson.decodeFromString(DevicesOut.serializer(), json).devices.map { it.kind })
    }

    @Test
    fun `a message without attachments says so`() {
        val message = MessageIn("a", "b", "in", 1, true, "received", "v1", emptyList())
        assertEquals(true, "\"attachments\":[]" in ApiJson.encodeToString(MessageIn.serializer(), message))
    }
}

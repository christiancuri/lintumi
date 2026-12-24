package com.lintumi.app.ui.inbox

import com.lintumi.app.core.Conversation
import com.lintumi.app.core.Message
import com.lintumi.app.core.MessageKind
import com.lintumi.app.core.MessageStatus
import org.junit.Assert.assertEquals
import org.junit.Test

class InboxFilterTest {
    private fun conversation(id: Long, title: String, address: String, unread: Int = 0, canReply: Boolean = true, code: String? = null) = Conversation(
        id, listOf(address), title, null,
        Message(MessageKind.Sms, id, id, listOf(address), address, "text", 1_000, MessageStatus.Received, unread == 0, null, code = code),
        unread, canReply, canReply,
    )

    private val tomas = conversation(1, "Tomás Rey", "+12025550143", unread = 2)
    private val bank = conversation(2, "Banco Aurora", "5550", canReply = false, code = "482913")
    private val all = listOf(tomas, bank)

    @Test
    fun `each filter keeps its own conversations`() {
        assertEquals(all, all.filtered(InboxFilter.All))
        assertEquals(listOf(tomas), all.filtered(InboxFilter.Unread))
        assertEquals(listOf(tomas), all.filtered(InboxFilter.People))
        assertEquals(listOf(bank), all.filtered(InboxFilter.Codes))
    }

    @Test
    fun `search ignores accents and number separators`() {
        assertEquals(listOf(tomas), all.filter { it.matches("tomas") })
        assertEquals(listOf(tomas), all.filter { it.matches("(202) 555-01") })
        assertEquals(emptyList<Conversation>(), all.filter { it.matches(" ") })
        assertEquals(emptyList<Conversation>(), all.filter { it.matches("xyz 555") })
    }

    @Test
    fun `a code is fresh for ten minutes`() {
        assertEquals(true, bank.last.hasFreshCode(1_000 + 9 * 60_000))
        assertEquals(false, bank.last.hasFreshCode(1_000 + 10 * 60_000))
        assertEquals(false, tomas.last.hasFreshCode(1_000))
    }
}

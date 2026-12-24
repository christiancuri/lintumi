package com.lintumi.app.sms

import com.lintumi.app.core.MessageKind.Mms
import com.lintumi.app.core.MessageKind.Sms
import org.junit.Assert.assertEquals
import org.junit.Test

class MessageHeadTest {
    @Test
    fun `each conversation is its latest message, the most recent first`() {
        val old = MessageHead(Sms, 1, threadId = 10, at = 100, unread = false)
        val sms = MessageHead(Sms, 2, threadId = 20, at = 200, unread = false)
        val mms = MessageHead(Mms, 2, threadId = 10, at = 300, unread = false)
        assertEquals(listOf(ThreadHead(mms, 0), ThreadHead(sms, 0)), listOf(sms, old, mms).threads())
    }

    @Test
    fun `unread messages are counted across both tables`() {
        val heads = listOf(
            MessageHead(Sms, 1, threadId = 10, at = 100, unread = true),
            MessageHead(Mms, 1, threadId = 10, at = 200, unread = true),
            MessageHead(Sms, 2, threadId = 10, at = 300, unread = false),
        )
        assertEquals(2, heads.threads().single().unread)
    }

    @Test
    fun `no messages, no conversations`() = assertEquals(emptyList<ThreadHead>(), emptyList<MessageHead>().threads())
}

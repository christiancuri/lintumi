package com.lintumi.app.ui.conversation

import com.lintumi.app.core.Message
import com.lintumi.app.core.MessageKind
import com.lintumi.app.core.MessageStatus
import com.lintumi.app.core.SimBook
import com.lintumi.app.core.SimLine
import java.time.LocalDateTime
import java.time.ZoneId
import org.junit.Assert.assertEquals
import org.junit.Test

class ChatRowsTest {
    private val zone = ZoneId.of("America/Sao_Paulo")

    private fun at(day: Int, hour: Int, minute: Int) = LocalDateTime.of(2026, 12, day, hour, minute).atZone(zone).toInstant().toEpochMilli()
    private fun message(id: Long, at: Long, status: MessageStatus, from: String? = null) =
        Message(MessageKind.Sms, id, 1, listOf("+12025550143"), from, "text", at, status, true, null)

    private fun shape(rows: List<ChatRow>) = rows.reversed().map { row ->
        when (row) {
            is ChatRow.Day -> "day"
            is ChatRow.Item -> "${row.message.rowId}${if (row.first) "F" else ""}${if (row.last) "L" else ""}"
        }
    }

    @Test
    fun `joins a run and starts again after a gap, another side or another day`() {
        val rows = chatRows(
            listOf(
                message(1, at(22, 23, 58), MessageStatus.Received),
                message(2, at(23, 0, 1), MessageStatus.Received),
                message(3, at(23, 0, 2), MessageStatus.Received),
                message(4, at(23, 0, 3), MessageStatus.Delivered),
                message(5, at(23, 9, 0), MessageStatus.Delivered),
            ),
            zone,
        )
        assertEquals(listOf("day", "1FL", "day", "2F", "3L", "4FL", "5FL"), shape(rows))
    }

    @Test
    fun `every failed message keeps its own retry line`() {
        val rows = chatRows(
            listOf(message(1, at(23, 9, 0), MessageStatus.Failed), message(2, at(23, 9, 1), MessageStatus.Failed)), zone,
        )
        assertEquals(listOf("day", "1FL", "2FL"), shape(rows))
    }

    @Test
    fun `people in a group do not share a run`() {
        val rows = chatRows(
            listOf(message(1, at(23, 9, 0), MessageStatus.Received, "a"), message(2, at(23, 9, 1), MessageStatus.Received, "b")), zone,
        )
        assertEquals(listOf("day", "1FL", "2FL"), shape(rows))
    }

    @Test
    fun `only a text on another line than the last known one says so`() {
        val lines = listOf(null, 1, 1, null, 2, 1)
        val texts = lines.mapIndexed { index, line -> message(index + 1L, at(23, 9, index), MessageStatus.Received).copy(subscriptionId = line) }
        val marked = chatRows(texts, zone).filterIsInstance<ChatRow.Item>().filter { it.newLine }.map { it.message.rowId }
        assertEquals(listOf(6L, 5L), marked)
    }

    @Test
    fun `a failed text offers its own line only while it is in the phone`() {
        val failed = message(1, at(23, 9, 0), MessageStatus.Failed).copy(subscriptionId = 1)
        val book = SimBook(listOf(SimLine(1, 1), SimLine(2, 2)))
        assertEquals(RetryChoices(true, listOf(book.all[1])), retryChoices(failed, book))
        val gone = SimBook(listOf(SimLine(1, null), SimLine(2, 2)))
        assertEquals(RetryChoices(false, listOf(gone.all[1])), retryChoices(failed, gone))
        // As before lines had names.
        assertEquals(RetryChoices(true, emptyList()), retryChoices(failed, SimBook(listOf(SimLine(1, 1)))))
        assertEquals(RetryChoices(true, emptyList()), retryChoices(failed.copy(subscriptionId = null), book))
    }

    @Test
    fun `sorts by time and gives every row its own key`() {
        val rows = chatRows(
            listOf(message(2, at(23, 9, 1), MessageStatus.Sent), message(1, at(23, 9, 0), MessageStatus.Sent)), zone,
        )
        assertEquals(listOf("day", "1F", "2L"), shape(rows))
        assertEquals(rows.size, rows.map { it.key }.toSet().size)
    }
}

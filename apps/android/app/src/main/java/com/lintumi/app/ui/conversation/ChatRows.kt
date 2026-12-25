package com.lintumi.app.ui.conversation

import com.lintumi.app.core.Message
import com.lintumi.app.core.MessageStatus
import java.time.Instant
import java.time.ZoneId

sealed interface ChatRow {
    val key: String

    data class Day(val at: Long) : ChatRow {
        override val key get() = "day:$at"
    }

    data class Item(
        val message: Message,
        /** First of a run from the same person: groups show the name there. */
        val first: Boolean,
        /** Last of a run: the time or status goes under it. */
        val last: Boolean,
        /** Came or went by another line than the text before. */
        val newLine: Boolean = false,
    ) : ChatRow {
        override val key get() = message.key
    }
}

private const val RUN_GAP_MS = 10 * 60_000L

/** Newest first, as the list is drawn from the bottom up. */
fun chatRows(messages: List<Message>, zone: ZoneId): List<ChatRow> {
    val sorted = messages.sortedBy { it.at }
    fun day(message: Message) = Instant.ofEpochMilli(message.at).atZone(zone).toLocalDate()
    val rows = ArrayList<ChatRow>(sorted.size + 8)
    var line: Int? = null
    sorted.forEachIndexed { index, message ->
        val before = sorted.getOrNull(index - 1)
        val after = sorted.getOrNull(index + 1)
        if (before == null || day(before) != day(message)) rows += ChatRow.Day(message.at)
        rows += ChatRow.Item(
            message,
            first = before == null || !sameRun(before, message) || day(before) != day(message),
            last = after == null || !sameRun(message, after) || day(after) != day(message),
            newLine = line != null && message.subscriptionId != null && message.subscriptionId != line,
        )
        line = message.subscriptionId ?: line
    }
    return rows.asReversed()
}

private fun sameRun(a: Message, b: Message): Boolean =
    a.outgoing == b.outgoing && a.from == b.from && b.at - a.at < RUN_GAP_MS &&
        // A status that differs has to be readable on its own message.
        a.status == b.status && a.status != MessageStatus.Failed

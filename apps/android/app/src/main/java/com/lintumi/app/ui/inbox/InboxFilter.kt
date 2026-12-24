package com.lintumi.app.ui.inbox

import com.lintumi.app.core.Conversation
import com.lintumi.app.core.Message
import java.text.Normalizer

enum class InboxFilter { All, Unread, People, Codes }

internal const val CODE_FRESH_MS = 10 * 60_000L

/** A code that is probably still being waited for. */
fun Message.hasFreshCode(now: Long): Boolean = code != null && !outgoing && now - at < CODE_FRESH_MS

fun List<Conversation>.filtered(filter: InboxFilter): List<Conversation> = when (filter) {
    InboxFilter.All -> this
    InboxFilter.Unread -> filter { it.unread > 0 }
    InboxFilter.People -> filter { it.canReply && it.last.code == null }
    InboxFilter.Codes -> filter { it.last.code != null }
}

/** Ignores case and accents, so "tomas" finds "Tomás". Digits also match formatted numbers. */
fun Conversation.matches(query: String): Boolean {
    val text = query.trim().plain()
    if (text.isEmpty()) return false
    val digits = query.filter { it.isDigit() }
    val asNumber = digits.length >= 3 && query.none { it.isLetter() }
    return title.plain().contains(text) || (asNumber && addresses.any { address -> address.filter { it.isDigit() }.contains(digits) })
}

private val Marks = Regex("\\p{Mn}+")
private fun String.plain() = Normalizer.normalize(this, Normalizer.Form.NFD).replace(Marks, "").lowercase()

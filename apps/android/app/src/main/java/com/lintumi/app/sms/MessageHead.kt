package com.lintumi.app.sms

import com.lintumi.app.core.MessageKind

/** What the conversation list needs to know about a message before reading its content. */
data class MessageHead(val kind: MessageKind, val rowId: Long, val threadId: Long, val at: Long, val unread: Boolean)

data class ThreadHead(val last: MessageHead, val unread: Int)

/** One entry for each conversation, the most recent first. */
fun List<MessageHead>.threads(): List<ThreadHead> = groupBy { it.threadId }.values
    .map { heads -> ThreadHead(heads.maxBy { it.at }, heads.count { it.unread }) }
    .sortedByDescending { it.last.at }

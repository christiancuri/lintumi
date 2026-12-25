package com.lintumi.app.core

import android.net.Uri

enum class MessageStatus { Received, Pending, Sent, Delivered, Failed }
enum class MessageKind(val wire: String) { Sms("sms"), Mms("mms") }

/** An announced MMS whose content is not on the phone yet. [Failed] is retried by itself; [Gone] is not. */
enum class Download { Running, Failed, Gone }

data class Attachment(val uri: Uri, val mime: String, val name: String, val size: Long)

/** [rowId] is the row in the system SMS or MMS table; it is only unique together with [kind]. */
data class Message(
    val kind: MessageKind,
    val rowId: Long,
    val threadId: Long,
    /** Everyone in the conversation except the owner of the phone. */
    val addresses: List<String>,
    /** Sender of an incoming message; null when outgoing. */
    val from: String?,
    val body: String,
    val at: Long,
    val status: MessageStatus,
    val read: Boolean,
    /** 1 or 2; null when unknown. */
    val simSlot: Int?,
    val attachments: List<Attachment> = emptyList(),
    /** One-time code found in an incoming text. */
    val code: String? = null,
    /** Set only while the content of an MMS is missing; MessageSender.retry downloads it again. */
    val download: Download? = null,
    /** The SIM it came or went by, also when it is no longer in the phone; null when unknown. */
    val subscriptionId: Int? = null,
) {
    val outgoing: Boolean get() = status != MessageStatus.Received
    val key: String get() = "${kind.wire}:$rowId"
}

data class Conversation(
    val threadId: Long,
    val addresses: List<String>,
    /** Contact name, else the formatted address; joined with ", " for groups. */
    val title: String,
    val photo: Uri?,
    val last: Message,
    val unread: Int,
    /** False for alphanumeric senders and short codes that cannot be called or answered. */
    val canReply: Boolean,
    val canCall: Boolean,
)

data class ContactHit(val name: String, val address: String, val photo: Uri?)

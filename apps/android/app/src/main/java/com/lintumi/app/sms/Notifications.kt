package com.lintumi.app.sms

import android.annotation.SuppressLint
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.ClipData
import android.content.ClipDescription
import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import android.os.Build
import android.os.PersistableBundle
import androidx.core.app.NotificationCompat
import androidx.core.app.NotificationManagerCompat
import androidx.core.app.Person
import androidx.core.app.RemoteInput
import androidx.core.net.toUri
import com.lintumi.app.MainActivity
import com.lintumi.app.R
import com.lintumi.app.core.Conversation
import com.lintumi.app.core.Message

class Notifications(private val context: Context) {
    private val manager = NotificationManagerCompat.from(context)
    private val history = HashMap<Long, MutableList<Pair<Person, Message>>>()

    /** The conversation on screen: its texts do not notify. */
    @Volatile var visibleThread: Long? = null

    fun createChannels() {
        val system = context.getSystemService(NotificationManager::class.java)
        system.createNotificationChannel(
            NotificationChannel(MESSAGES, context.getString(R.string.notify_channel_messages), NotificationManager.IMPORTANCE_HIGH).apply {
                lockscreenVisibility = NotificationCompat.VISIBILITY_PRIVATE
            },
        )
        system.createNotificationChannel(
            NotificationChannel(CONNECTION, context.getString(R.string.notify_channel_connection), NotificationManager.IMPORTANCE_MIN),
        )
    }

    @SuppressLint("MissingPermission")
    fun show(conversation: Conversation, message: Message, senderName: String) {
        if (visibleThread == conversation.threadId || !manager.areNotificationsEnabled()) return
        val sender = Person.Builder().setName(senderName).setKey(message.from).build()
        val lines = synchronized(history) {
            history.getOrPut(conversation.threadId) { mutableListOf() }.apply {
                add(sender to message)
                while (size > 8) removeAt(0)
            }.toList()
        }
        val me = Person.Builder().setName(context.getString(R.string.notify_me)).build()
        val style = NotificationCompat.MessagingStyle(me).setGroupConversation(conversation.addresses.size > 1)
        if (conversation.addresses.size > 1) style.conversationTitle = conversation.title
        for ((person, line) in lines) style.addMessage(line.body.ifEmpty { context.getString(R.string.notify_attachment) }, line.at, person)

        val open = PendingIntent.getActivity(
            context, 0,
            Intent(context, MainActivity::class.java).setAction(OPEN).setData("lintumi-thread://${conversation.threadId}".toUri()),
            PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE,
        )
        val builder = NotificationCompat.Builder(context, MESSAGES)
            .setSmallIcon(R.drawable.ic_stat_lintumi)
            .setStyle(style)
            .setCategory(NotificationCompat.CATEGORY_MESSAGE)
            .setPriority(NotificationCompat.PRIORITY_HIGH)
            .setContentIntent(open)
            .setAutoCancel(true)
        message.code?.let { code ->
            builder.addAction(0, context.getString(R.string.notify_copy, code), action(COPY, conversation.threadId) { putExtra(CODE, code) })
        }
        if (conversation.canReply) {
            val input = RemoteInput.Builder(REPLY_TEXT).setLabel(context.getString(R.string.notify_reply)).build()
            builder.addAction(
                NotificationCompat.Action.Builder(0, context.getString(R.string.notify_reply), action(REPLY, conversation.threadId, mutable = true) {
                    putExtra(SIM, message.simSlot ?: 0)
                }).addRemoteInput(input).setAllowGeneratedReplies(true).build(),
            )
        }
        builder.addAction(0, context.getString(R.string.notify_read), action(READ, conversation.threadId))
        manager.notify(TAG, conversation.threadId.toInt(), builder.build())
    }

    fun cancel(threadId: Long) {
        synchronized(history) { history.remove(threadId) }
        manager.cancel(TAG, threadId.toInt())
    }

    fun connection() = NotificationCompat.Builder(context, CONNECTION)
        .setSmallIcon(R.drawable.ic_stat_lintumi)
        .setContentTitle(context.getString(R.string.notify_connected))
        .setPriority(NotificationCompat.PRIORITY_MIN)
        .setOngoing(true)
        .setContentIntent(
            PendingIntent.getActivity(context, 1, Intent(context, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE),
        )
        .build()

    private fun action(name: String, threadId: Long, mutable: Boolean = false, extras: Intent.() -> Unit = {}): PendingIntent {
        val intent = Intent(context, NotificationActionReceiver::class.java).setAction(name)
            .setData("lintumi-thread://$threadId".toUri()).apply(extras)
        // Direct reply needs a mutable intent: the system adds the typed text. The target is explicit.
        val flag = if (!mutable) PendingIntent.FLAG_IMMUTABLE else if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) PendingIntent.FLAG_MUTABLE else 0
        return PendingIntent.getBroadcast(context, 0, intent, PendingIntent.FLAG_UPDATE_CURRENT or flag)
    }

    companion object {
        const val MESSAGES = "messages"
        const val CONNECTION = "connection"
        const val OPEN = "com.lintumi.app.OPEN"
        const val COPY = "com.lintumi.app.COPY"
        const val REPLY = "com.lintumi.app.REPLY"
        const val READ = "com.lintumi.app.READ"
        const val REPLY_TEXT = "reply"
        const val CODE = "code"
        const val SIM = "sim"
        private const val TAG = "thread"
    }
}

class NotificationActionReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        val threadId = intent.data?.host?.toLongOrNull() ?: return
        val reply = RemoteInput.getResultsFromIntent(intent)?.getCharSequence(Notifications.REPLY_TEXT)?.toString()
        when (intent.action) {
            Notifications.COPY -> {
                val clip = ClipData.newPlainText("code", intent.getStringExtra(Notifications.CODE))
                val key = if (Build.VERSION.SDK_INT >= 33) ClipDescription.EXTRA_IS_SENSITIVE else "android.content.extra.IS_SENSITIVE"
                clip.description.extras = PersistableBundle().apply { putBoolean(key, true) }
                context.getSystemService(ClipboardManager::class.java).setPrimaryClip(clip)
                async(context) { it.messages.markRead(threadId) }
            }
            Notifications.READ -> async(context) { it.messages.markRead(threadId) }
            Notifications.REPLY -> async(context) { container ->
                val conversation = container.messages.conversation(threadId)
                if (conversation != null && !reply.isNullOrBlank()) {
                    container.sender.send(conversation.addresses, reply, intent.getIntExtra(Notifications.SIM, 0).takeIf { it > 0 })
                }
                container.messages.markRead(threadId)
            }
        }
    }
}

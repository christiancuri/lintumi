package com.lintumi.app

import android.app.Application
import android.content.Context
import com.lintumi.app.core.MessageKind
import com.lintumi.app.core.Services
import com.lintumi.app.data.Api
import com.lintumi.app.data.LocalDb
import com.lintumi.app.data.SecretStore
import com.lintumi.app.data.StoredSettings
import com.lintumi.app.mms.AospMmsTransport
import com.lintumi.app.sms.Addresses
import com.lintumi.app.sms.Contacts
import com.lintumi.app.sms.Notifications
import com.lintumi.app.sms.RescueBox
import com.lintumi.app.sms.SmsStore
import com.lintumi.app.sms.SystemMessageRepository
import com.lintumi.app.sms.SystemMessageSender
import com.lintumi.app.sync.ConnectionService
import com.lintumi.app.sync.Remote
import com.lintumi.app.sync.SyncEngine
import com.lintumi.app.sync.SyncWorker
import com.lintumi.app.sync.quietly
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.launch

class LintumiApplication : Application() {
    val container by lazy { AppContainer(this) }

    override fun onCreate() {
        super.onCreate()
        container.notifications.createChannels()
        container.scope.launch {
            container.recover()
            if (container.remote.signedIn) ConnectionService.update(this@LintumiApplication)
        }
    }
}

val Context.container: AppContainer get() = (applicationContext as LintumiApplication).container

/** Manual wiring: one instance per process. */
class AppContainer(private val app: Application) : Services {
    val scope = CoroutineScope(SupervisorJob() + Dispatchers.Default)
    override val settings = StoredSettings(app)
    val store = SmsStore(app)
    val rescue = RescueBox(app, store)
    val notifications = Notifications(app)
    private val contacts = Contacts(app)
    private val addresses = Addresses(app)
    override val messages = SystemMessageRepository(app, store, contacts, addresses, notifications, scope)
    val mms by lazy { AospMmsTransport(app, { row, _ -> onReceived(MessageKind.Mms, row) }, { onChanged() }) }
    override val sender = SystemMessageSender(app, store, { mms }) { slot ->
        messages.sims().firstOrNull { it.slot == slot }?.subscriptionId
    }
    private val secrets = SecretStore(app)
    private val db = LocalDb(app)
    val api: Api = Api(secrets, { settings.settings.value.serverUrl }, onSignedOut = { remote.forget() })
    private val engine = SyncEngine(app, api, secrets, db, store, contacts, addresses, sender) { settings.settings.value.historyDays }
    override val remote: Remote = Remote(app, scope, api, secrets, db, engine)

    /** Finishes what a crash, a reboot or a full disk interrupted. */
    suspend fun recover() {
        rescue.flush().forEach { onReceived(MessageKind.Sms, it) }
        if (!store.isDefaultApp) return
        for ((file, pdu, subscription) in rescue.pushes()) {
            if (quietly { mms.onPush(pdu, subscription) }) file.delete()
        }
        quietly { mms.recover() }
    }

    suspend fun onReceived(kind: MessageKind, rowId: Long) {
        val message = store.message(kind, rowId) ?: return
        val conversation = messages.conversation(message.threadId) ?: return
        val from = message.from.orEmpty()
        notifications.show(conversation, message, contacts.lookup(from).name ?: addresses.display(from))
        onChanged()
    }

    fun onChanged() {
        messages.nudge()
        if (remote.signedIn) {
            remote.trigger()
            // Also covers the process being stopped before the upload ends.
            SyncWorker.once(app)
        }
    }
}

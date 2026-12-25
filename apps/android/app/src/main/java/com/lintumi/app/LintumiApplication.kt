package com.lintumi.app

import android.app.Application
import android.content.Context
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.ProcessLifecycleOwner
import androidx.lifecycle.lifecycleScope
import androidx.lifecycle.repeatOnLifecycle
import com.lintumi.app.core.MessageKind
import com.lintumi.app.core.Services
import com.lintumi.app.data.Api
import com.lintumi.app.data.LocalDb
import com.lintumi.app.data.PushTokenIn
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
import com.lintumi.app.sms.SystemSims
import com.lintumi.app.sync.Background
import com.lintumi.app.sync.FirebaseTokens
import com.lintumi.app.sync.Live
import com.lintumi.app.sync.Push
import com.lintumi.app.sync.Remote
import com.lintumi.app.sync.SyncEngine
import com.lintumi.app.sync.SyncWorker
import com.lintumi.app.sync.quietly
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.drop
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.launch

class LintumiApplication : Application() {
    val container by lazy { AppContainer(this) }

    override fun onCreate() {
        super.onCreate()
        container.notifications.createChannels()
        container.scope.launch {
            container.refreshSims()
            container.recover()
            // Also signed out: a token that could not be deleted then is deleted now.
            Background.update(this@LintumiApplication)
        }
        ProcessLifecycleOwner.get().run {
            lifecycleScope.launch(Dispatchers.Default) { repeatOnLifecycle(Lifecycle.State.STARTED) { container.live.run() } }
        }
        // An answer on the consent screen starts or stops sync at once.
        container.scope.launch {
            container.settings.settings.map { it.consent.given }.distinctUntilChanged().drop(1).collect {
                container.remote.settle()
                container.remote.trigger()
            }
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
    override val messages = SystemMessageRepository(app, store, contacts, addresses, notifications, scope) { onChanged() }
    val mms by lazy { AospMmsTransport(app, { row, _ -> onReceived(MessageKind.Mms, row) }, { onChanged() }) }
    private val secrets = SecretStore(app)
    private val db = LocalDb(app)
    override val sims = SystemSims(app, db, onSystemChange = { scope.launch { refreshSims() } }, onEdited = { onChanged() })
    override val sender = SystemMessageSender(app, store, { mms }) { id -> sims.book.value.inPhone.any { it.subscriptionId == id } }
    private val tokens = FirebaseTokens(app)
    val api: Api = Api(secrets, { settings.settings.value.serverUrl }, onSignedOut = { remote.forget() })
    private val engine = SyncEngine(
        app, api, secrets, db, store, contacts, addresses, sender, sims,
        historyDays = { settings.settings.value.historyDays }, mayUpload = { remote.gate.open },
    )
    val push: Push = Push(
        tokens, open = { remote.gate.open }, read = { secrets.value.push }, write = { next -> secrets.update { it.copy(push = next) } },
        send = { api.run("PUT", "/devices/me/push", PushTokenIn(it)) },
    )
    override val remote: Remote = Remote(app, scope, api, secrets, db, engine, push) { settings.settings.value.consent.given }
    val live = Live(remote, api, messages.changes)

    init { if (secrets.value.push.on) tokens.start() }

    /** Finishes what a crash, a reboot or a full disk interrupted. */
    suspend fun recover() {
        // Without the role the system drops what is written to the store.
        if (!store.isDefaultApp) return
        rescue.flush().forEach { onReceived(MessageKind.Sms, it) }
        for ((file, pdu, subscription) in rescue.pushes()) {
            if (quietly { mms.onPush(pdu, subscription) }) file.delete()
        }
        quietly { mms.recover() }
    }

    /** A SIM was put in or taken out, or a permission to read them was given. */
    fun refreshSims() {
        if (sims.refresh()) onChanged()
    }

    suspend fun onReceived(kind: MessageKind, rowId: Long) {
        val message = store.message(kind, rowId) ?: return
        // The first text of a new SIM.
        if (sims.book.value.find(message.subscriptionId) == null) sims.refresh()
        val conversation = messages.conversation(message.threadId) ?: return
        val from = message.from.orEmpty()
        notifications.show(conversation, message, contacts.lookup(from).name ?: addresses.display(from), sims.book.value)
        onChanged()
    }

    fun onChanged() {
        messages.nudge()
        if (remote.gate.open) {
            remote.trigger()
            // Also covers the process being stopped before the upload ends.
            SyncWorker.once(app)
        }
    }
}

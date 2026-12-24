package com.lintumi.app.sync

import android.content.Context
import android.os.Build
import android.util.Log
import com.lintumi.app.core.AccountState
import com.lintumi.app.core.AppException
import com.lintumi.app.core.LinkedDevice
import com.lintumi.app.core.PairingRequest
import com.lintumi.app.core.RemoteAccess
import com.lintumi.app.crypto.Crypto
import com.lintumi.app.crypto.KeyBundle
import com.lintumi.app.crypto.unb64u
import com.lintumi.app.data.Api
import com.lintumi.app.data.ApproveIn
import com.lintumi.app.data.ApproveOut
import com.lintumi.app.data.Credentials
import com.lintumi.app.data.DeviceIn
import com.lintumi.app.data.DeviceOut
import com.lintumi.app.data.DevicesOut
import com.lintumi.app.data.GoogleIn
import com.lintumi.app.data.GoogleProofIn
import com.lintumi.app.data.LocalDb
import com.lintumi.app.data.PairingOut
import com.lintumi.app.data.PasswordIn
import com.lintumi.app.data.RotateEntry
import com.lintumi.app.data.RotateIn
import com.lintumi.app.data.SecretStore
import com.lintumi.app.data.SessionOut
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import androidx.core.net.toUri

class Remote(
    private val context: Context,
    private val scope: CoroutineScope,
    private val api: Api,
    private val secrets: SecretStore,
    private val db: LocalDb,
    private val engine: SyncEngine,
) : RemoteAccess {
    override val account = MutableStateFlow(stateOf())
    override val devices = MutableStateFlow<List<LinkedDevice>>(emptyList())
    override val lastSyncAt = MutableStateFlow<Long?>(null)
    private val setup = Mutex()

    val signedIn: Boolean get() = secrets.value.refreshToken != null

    private fun stateOf(): AccountState =
        secrets.value.let { if (it.refreshToken == null) AccountState.SignedOut else AccountState.SignedIn(it.email.orEmpty(), it.google) }

    override suspend fun register(email: String, password: String) =
        enter(api.call("POST", "/auth/register", Credentials(email.trim(), password, thisPhone()), auth = false), google = false)
    override suspend fun login(email: String, password: String) =
        enter(api.call("POST", "/auth/login", Credentials(email.trim(), password, thisPhone()), auth = false), google = false)
    override suspend fun continueWithGoogle(idToken: String) =
        enter(api.call("POST", "/auth/google", GoogleIn(idToken, thisPhone()), auth = false), google = true)

    private fun thisPhone() =
        DeviceIn("android", "${Build.MANUFACTURER.replaceFirstChar(Char::uppercase)} ${Build.MODEL}", secrets.value.installId)

    private fun enter(session: SessionOut, google: Boolean) {
        if (secrets.value.bundle == null) {
            db.clear()
            secrets.update { it.copy(bundle = KeyBundle.create(), resetPending = true) }
        }
        secrets.update { it.copy(google = google) }
        api.accept(session)
        account.value = stateOf()
        ConnectionService.update(context)
        trigger()
    }

    override suspend fun signOut() {
        runCatching { api.post("/auth/logout") }
        forget()
    }

    override suspend fun deleteAccount(password: String) {
        api.run("DELETE", "/me", PasswordIn(password))
        forget()
    }

    override suspend fun deleteGoogleAccount(idToken: String) {
        api.run("DELETE", "/me", GoogleProofIn(idToken))
        forget()
    }

    /** The bundle goes too: another account must never be written with this one's keys. */
    fun forget() {
        secrets.update { it.copy(refreshToken = null, email = null, google = false, bundle = null, resetPending = false, rotationPending = false, deviceKeys = emptyMap()) }
        api.forgetAccess()
        db.clear()
        devices.value = emptyList()
        lastSyncAt.value = null
        account.value = stateOf()
        ConnectionService.update(context)
    }

    private suspend fun loadDevices(): List<DeviceOut> {
        val list = api.get<DevicesOut>("/devices").devices
        devices.value = list.filter { it.kind != "android" }.map { LinkedDevice(it.id, it.kind, it.name, it.lastSeenAt, it.current) }
        return list
    }

    override suspend fun refreshDevices() { loadDevices() }

    override suspend fun readPairing(qr: String): PairingRequest {
        val uri = qr.trim().toUri()
        val id = uri.takeIf { it.isHierarchical && it.scheme == "lintumi" && it.host == "link" }?.getQueryParameter("id")
        val key = if (id == null) null else uri.getQueryParameter("k")
        val secret = if (id == null) null else uri.getQueryParameter("s")
        val valid = id != null && id.matches(Regex("[A-Za-z0-9_-]{1,64}")) && key != null && secret != null &&
            runCatching { Crypto.decodePublic(key.unb64u()); secret.unb64u().size == 32 }.getOrDefault(false)
        if (!valid) throw AppException("bad_qr")
        val pairing: PairingOut = api.get("/pairings/$id")
        // The QR code is the truth: a server that swaps the key is caught here.
        if (pairing.publicKey != key) throw AppException("bad_qr")
        return PairingRequest(id, pairing.name, pairing.kind, key, secret)
    }

    override suspend fun approve(request: PairingRequest) {
        prepare()
        val bundle = secrets.value.bundle ?: throw AppException("unauthorized")
        val wrapped = Crypto.wrap(bundle, request.publicKey.unb64u(), request.secret.unb64u(), "lintumi/v1/pair|${request.id}")
        val device: ApproveOut = api.call("POST", "/pairings/${request.id}/approve", ApproveIn(wrapped.publicKey, wrapped.wrapped))
        secrets.update { it.copy(deviceKeys = it.deviceKeys + (device.device.id to request.publicKey)) }
        loadDevices()
        trigger()
    }

    override suspend fun unlink(deviceId: String) {
        secrets.update { it.copy(rotationPending = true) }
        api.delete("/devices/$deviceId")
        loadDevices()
        prepare()
        trigger()
    }

    /** Finishes what a lost connection may have interrupted. */
    private suspend fun prepare() = setup.withLock {
        if (secrets.value.resetPending) {
            api.post("/sync/reset")
            db.clearSynced()
            secrets.update { it.copy(resetPending = false) }
        }
        if (secrets.value.rotationPending) {
            val next = secrets.value.bundle?.rotated() ?: return@withLock
            val (known, unknown) = loadDevices().filter { it.kind != "android" }.partition { it.id in secrets.value.deviceKeys }
            // This phone never saw their QR code, so it cannot tell whose key it would be.
            unknown.forEach { api.delete("/devices/${it.id}") }
            val entries = known.map { device ->
                val key = secrets.value.deviceKeys.getValue(device.id)
                val wrapped = Crypto.wrap(next, key.unb64u(), ByteArray(0), "lintumi/v1/rotate|${device.id}|${next.epoch}")
                RotateEntry(device.id, wrapped.publicKey, wrapped.wrapped)
            }
            api.run("POST", "/keys/rotate", RotateIn(next.epoch, entries))
            val linked = known.map { it.id }.toSet()
            secrets.update { it.copy(bundle = next, rotationPending = false, deviceKeys = it.deviceKeys.filterKeys(linked::contains)) }
        }
    }

    override suspend fun syncNow() {
        if (!signedIn) return
        prepare()
        engine.runCommands()
        engine.upload()
        engine.reportStates()
        lastSyncAt.value = System.currentTimeMillis()
    }

    suspend fun commandsNow() {
        if (!signedIn) return
        prepare()
        engine.runCommands()
    }

    fun trigger() {
        scope.launch { quietly { syncNow() } }
    }
}

/** Background work retries on its own, so a failure is only worth a log line. */
internal suspend fun quietly(work: suspend () -> Unit): Boolean = try {
    work()
    true
} catch (error: kotlinx.coroutines.CancellationException) {
    throw error
} catch (error: Exception) {
    Log.w("lintumi", "Sync: ${(error as? AppException)?.code ?: error.javaClass.simpleName}")
    false
}

package com.lintumi.app.data

import com.lintumi.app.core.AppException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.runInterruptible
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import kotlinx.serialization.serializer
import okhttp3.Call
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody
import okhttp3.RequestBody.Companion.toRequestBody
import okhttp3.Response
import java.io.IOException
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicReference

@Serializable data class DeviceIn(val kind: String, val name: String, val installId: String)
@Serializable data class Credentials(val email: String, val password: String, val device: DeviceIn)
@Serializable data class GoogleIn(val idToken: String, val device: DeviceIn)
@Serializable data class RefreshIn(val refreshToken: String)
@Serializable data class PasswordIn(val password: String)
@Serializable data class GoogleProofIn(val googleIdToken: String)
@Serializable data class UserOut(val id: String, val email: String)
@Serializable data class DeviceOut(
    val id: String, val kind: String, val name: String, val lastSeenAt: Long? = null, val current: Boolean = false, val publicKey: String? = null,
    val pushEnabled: Boolean = false,
)
@Serializable data class PushTokenIn(val token: String)
@Serializable data class SessionOut(val accessToken: String, val refreshToken: String, val user: UserOut, val device: DeviceOut)
@Serializable data class DevicesOut(val devices: List<DeviceOut>)
@Serializable data class PairingOut(val id: String, val kind: String, val name: String, val publicKey: String, val expiresAt: Long)
@Serializable data class ApproveIn(val publicKey: String, val wrapped: String)
@Serializable data class ApproveOut(val device: DeviceOut)
@Serializable data class RotateEntry(val deviceId: String, val publicKey: String, val wrapped: String)
@Serializable data class RotateIn(val epoch: Int, val entries: List<RotateEntry>)
@Serializable data class MessageIn(
    val id: String, val conversationId: String, val direction: String, val at: Long, val read: Boolean, val status: String, val payload: String,
    /** Ids of its attachments, so the server can delete them with the message. */
    val attachments: List<String>,
)
@Serializable data class MessagesIn(val messages: List<MessageIn>, val deleted: List<String>)
@Serializable data class ContactIn(val id: String, val payload: String)
@Serializable data class ContactsIn(val contacts: List<ContactIn>, val deleted: List<String>)
@Serializable data class SimIn(val id: String, val payload: String)
@Serializable data class SimsIn(val sims: List<SimIn>, val deleted: List<String>)
@Serializable data class CommandOut(val id: String, val type: String, val payload: String, val state: String, val expiresAt: Long, val createdAt: Long = 0)
@Serializable data class CommandsOut(val commands: List<CommandOut>)
@Serializable data class StateIn(val state: String, val errorCode: String? = null, val messageId: String? = null)
@Serializable private data class ErrorOut(val error: Body) { @Serializable data class Body(val code: String) }

val ApiJson = Json { ignoreUnknownKeys = true; explicitNulls = false }

/** The server routes in docs/api.md. Throws [AppException] with the server's code, or "network". */
class Api(private val secrets: SecretStore, private val serverUrl: () -> String, private val onSignedOut: () -> Unit) {
    private val http = OkHttpClient.Builder()
        .connectTimeout(15, TimeUnit.SECONDS).readTimeout(60, TimeUnit.SECONDS).writeTimeout(60, TimeUnit.SECONDS).build()

    @Volatile private var accessToken: String? = null
    private val refreshLock = Any()

    fun forgetAccess() { accessToken = null }

    fun accept(session: SessionOut) {
        secrets.update { it.copy(refreshToken = session.refreshToken, email = session.user.email) }
        accessToken = session.accessToken
    }

    suspend inline fun <reified I, reified O> call(method: String, path: String, body: I, auth: Boolean = true): O =
        ApiJson.decodeFromString(serializer<O>(), send(method, path, ApiJson.encodeToString(serializer<I>(), body), auth))

    suspend inline fun <reified I> run(method: String, path: String, body: I) {
        send(method, path, ApiJson.encodeToString(serializer<I>(), body), true)
    }

    suspend inline fun <reified O> get(path: String): O = ApiJson.decodeFromString(serializer<O>(), send("GET", path, null, true))
    suspend fun delete(path: String) { send("DELETE", path, null, true) }
    suspend fun post(path: String) { send("POST", path, "{}", true) }

    suspend fun send(method: String, path: String, json: String?, auth: Boolean): String =
        runInterruptible(Dispatchers.IO) { execute(request(method, path, json?.toRequestBody(JSON)), auth).use { it.body.string() } }

    suspend fun upload(path: String, bytes: ByteArray, epoch: Int): Unit = runInterruptible(Dispatchers.IO) {
        val request = request("POST", path, bytes.toRequestBody(BYTES)).newBuilder().header(EPOCH, "$epoch").build()
        execute(request, true).close()
    }

    /** The epoch and the encrypted bytes. */
    suspend fun download(path: String): Pair<Int, ByteArray> = runInterruptible(Dispatchers.IO) {
        execute(request("GET", path, null), true).use { (it.header(EPOCH)?.toIntOrNull() ?: 1) to it.body.bytes() }
    }

    /** Returns when the stream ends; [onEvent] gets every event name. */
    suspend fun listen(onOpen: () -> Unit, onEvent: (String) -> Unit) = coroutineScope {
        val call = AtomicReference<Call>()
        val reader = async(Dispatchers.IO) { read(call::set, onOpen, onEvent) }
        // A blocked read does not notice a cancelled coroutine: only closing the call ends it.
        try { reader.await() } finally { call.get()?.cancel() }
    }

    private fun read(onCall: (Call) -> Unit, onOpen: () -> Unit, onEvent: (String) -> Unit) {
        val request = request("GET", "/events", null).newBuilder().header("Accept", "text/event-stream").build()
        execute(request, true, onCall).use { response ->
            onOpen()
            val source = response.body.source()
            var event = "message"
            while (true) {
                val line = source.readUtf8Line() ?: return
                if (line.startsWith("event:")) event = line.substring(6).trim()
                if (line.isEmpty()) { onEvent(event); event = "" }
            }
        }
    }

    private fun request(method: String, path: String, body: RequestBody?): Request =
        Request.Builder().url("${serverUrl().trimEnd('/')}/api/v1$path").method(method, body).build()

    private fun execute(request: Request, auth: Boolean, onCall: (Call) -> Unit = {}): Response {
        if (!auth) return checked(attempt(request))
        val token = accessToken ?: refresh(null)
        val response = attempt(request.newBuilder().header("Authorization", "Bearer $token").build(), onCall)
        if (response.code != 401) return checked(response)
        response.close()
        return checked(attempt(request.newBuilder().header("Authorization", "Bearer ${refresh(token)}").build(), onCall))
    }

    private fun attempt(request: Request, onCall: (Call) -> Unit = {}): Response = try {
        http.newCall(request).also(onCall).execute()
    } catch (_: IOException) {
        throw AppException("network")
    } catch (_: IllegalArgumentException) {
        throw AppException("network")
    }

    private fun checked(response: Response): Response {
        if (response.isSuccessful) return response
        throw AppException(response.use(::codeOf))
    }

    private fun codeOf(response: Response): String =
        runCatching { ApiJson.decodeFromString(ErrorOut.serializer(), response.body.string()).error.code }.getOrDefault("server_error")

    /** One at a time: refresh tokens rotate, and using an old one ends the session. */
    private fun refresh(failed: String?): String = synchronized(refreshLock) {
        accessToken?.let { if (it != failed) return it }
        val token = secrets.value.refreshToken ?: throw AppException("unauthorized")
        val body = ApiJson.encodeToString(RefreshIn.serializer(), RefreshIn(token)).toRequestBody(JSON)
        val response = attempt(request("POST", "/auth/refresh", body))
        if (response.code == 401) {
            response.close()
            accessToken = null
            onSignedOut()
            throw AppException("unauthorized")
        }
        val session = checked(response).use { ApiJson.decodeFromString(SessionOut.serializer(), it.body.string()) }
        accept(session)
        session.accessToken
    }

    private companion object {
        val JSON = "application/json; charset=utf-8".toMediaType()
        val BYTES = "application/octet-stream".toMediaType()
        const val EPOCH = "x-lintumi-epoch"
    }
}

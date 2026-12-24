package com.lintumi.app.data

import android.content.Context
import androidx.datastore.core.DataStore
import androidx.datastore.preferences.core.Preferences
import androidx.datastore.preferences.core.booleanPreferencesKey
import androidx.datastore.preferences.core.edit
import androidx.datastore.preferences.core.intPreferencesKey
import androidx.datastore.preferences.core.stringPreferencesKey
import androidx.datastore.preferences.preferencesDataStore
import com.lintumi.app.BuildConfig
import com.lintumi.app.core.AppSettings
import com.lintumi.app.core.SettingsRepository
import com.lintumi.app.core.ThemeMode
import com.lintumi.app.crypto.KeyBundle
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.runBlocking
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import java.util.UUID

private val Context.store: DataStore<Preferences> by preferencesDataStore("lintumi")

class StoredSettings(context: Context) : SettingsRepository {
    private val store = context.store
    // Read once at start: the theme must be right on the first frame.
    private val state = MutableStateFlow(runBlocking { store.data.first() }.toSettings())
    override val settings: StateFlow<AppSettings> = state

    override suspend fun update(change: (AppSettings) -> AppSettings) {
        store.edit {
            val next = change(it.toSettings())
            it[THEME] = next.theme.name
            it[SETUP] = next.setupDone
            it[HISTORY] = next.historyDays
            it[SERVER] = next.serverUrl
            state.value = next
        }
    }

    private fun Preferences.toSettings() = AppSettings(
        theme = ThemeMode.entries.firstOrNull { it.name == this[THEME] } ?: ThemeMode.System,
        setupDone = this[SETUP] ?: false,
        historyDays = this[HISTORY] ?: 90,
        serverUrl = this[SERVER]?.takeIf { it.isNotBlank() } ?: BuildConfig.DEFAULT_SERVER_URL,
    )

    private companion object {
        val THEME = stringPreferencesKey("theme")
        val SETUP = booleanPreferencesKey("setup_done")
        val HISTORY = intPreferencesKey("history_days")
        val SERVER = stringPreferencesKey("server_url")
    }
}

/** What must survive a restart and must not be readable outside the app. */
@Serializable
data class Secrets(
    val installId: String = UUID.randomUUID().toString(),
    val refreshToken: String? = null,
    val email: String? = null,
    /** The account signs in with Google and has no password. */
    val google: Boolean = false,
    val bundle: KeyBundle? = null,
    /** The server was not told yet to forget what older keys wrote. */
    val resetPending: Boolean = false,
    /** A device was unlinked and the others still need the next key. */
    val rotationPending: Boolean = false,
    /** Device id to the public key read from its QR code. Keys the server reports are never trusted. */
    val deviceKeys: Map<String, String> = emptyMap(),
)

class SecretStore(context: Context) {
    private val store = context.store
    private val box = SecretBox()
    private val key = stringPreferencesKey("secrets")
    private val lock = Any()

    @Volatile var value: Secrets = runBlocking {
        val stored = store.data.first()[key]?.let(box::open)
        stored?.let { runCatching { Json.decodeFromString(Secrets.serializer(), it) }.getOrNull() }
    } ?: Secrets()
        private set

    /** Blocks until it is on disk: a rotated refresh token that is lost ends the session. */
    fun update(change: (Secrets) -> Secrets): Secrets = synchronized(lock) {
        val next = change(value)
        val sealed = box.seal(Json.encodeToString(Secrets.serializer(), next))
        runBlocking { store.edit { it[key] = sealed } }
        value = next
        next
    }
}

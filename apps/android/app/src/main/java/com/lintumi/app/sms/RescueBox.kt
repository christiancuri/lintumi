package com.lintumi.app.sms

import android.content.ContentUris
import android.content.Context
import android.util.Log
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import java.io.File
import java.util.UUID

/** Holds texts that the system store refused, so a full disk or a provider crash loses nothing. */
class RescueBox(context: Context, private val store: SmsStore) {
    @Serializable
    data class Incoming(val address: String, val body: String, val sentAt: Long, val subscriptionId: Int)

    private val folder = File(context.filesDir, "rescue").apply { mkdirs() }

    /** Returns the row id, or null when the text had to wait here. */
    fun store(incoming: Incoming): Long? = try {
        ContentUris.parseId(store.insertIncoming(incoming.address, incoming.body, incoming.sentAt, incoming.subscriptionId))
    } catch (error: Exception) {
        Log.e("lintumi", "SMS store insert failed: ${error.javaClass.simpleName}")
        File(folder, "${UUID.randomUUID()}.json").writeText(Json.encodeToString(Incoming.serializer(), incoming))
        null
    }

    /** Keeps a raw MMS push until it is stored; the caller deletes the file. */
    fun keepPush(pdu: ByteArray, subscriptionId: Int): File =
        File(folder, "${UUID.randomUUID()}.$subscriptionId.pdu").apply { writeBytes(pdu) }

    fun pushes(): List<Triple<File, ByteArray, Int>> = folder.listFiles().orEmpty().filter { it.extension == "pdu" }.map {
        Triple(it, it.readBytes(), it.name.split('.')[1].toIntOrNull() ?: -1)
    }

    fun flush(): List<Long> = folder.listFiles().orEmpty().filter { it.extension == "json" }.mapNotNull { file ->
        runCatching {
            val incoming = Json.decodeFromString(Incoming.serializer(), file.readText())
            val row = ContentUris.parseId(store.insertIncoming(incoming.address, incoming.body, incoming.sentAt, incoming.subscriptionId))
            file.delete()
            row
        }.getOrNull()
    }
}

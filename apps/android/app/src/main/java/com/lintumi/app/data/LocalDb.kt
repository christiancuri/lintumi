package com.lintumi.app.data

import android.content.ContentValues
import android.content.Context
import android.database.sqlite.SQLiteDatabase
import android.database.sqlite.SQLiteOpenHelper

/** What the server already has, and what was done for each remote command. Holds no message text. */
class LocalDb(context: Context) : SQLiteOpenHelper(context, "sync.db", null, 1) {
    override fun onCreate(db: SQLiteDatabase) {
        db.execSQL("CREATE TABLE synced (id TEXT PRIMARY KEY, kind TEXT NOT NULL, row_key TEXT NOT NULL, hash TEXT NOT NULL, at INTEGER NOT NULL)")
        db.execSQL("CREATE TABLE commands (id TEXT PRIMARY KEY, state TEXT NOT NULL, reported TEXT, error TEXT, row_key TEXT, at INTEGER NOT NULL)")
    }

    override fun onUpgrade(db: SQLiteDatabase, oldVersion: Int, newVersion: Int) = Unit

    data class Synced(val id: String, val rowKey: String, val hash: String, val at: Long)
    data class Command(val id: String, val state: String, val reported: String?, val error: String?, val rowKey: String?)

    fun synced(kind: String): Map<String, Synced> = buildMap {
        readableDatabase.rawQuery("SELECT id, row_key, hash, at FROM synced WHERE kind = ?", arrayOf(kind)).use {
            while (it.moveToNext()) put(it.getString(0), Synced(it.getString(0), it.getString(1), it.getString(2), it.getLong(3)))
        }
    }

    fun saveSynced(kind: String, saved: List<Synced>, deleted: List<String>) {
        val db = writableDatabase
        db.beginTransaction()
        try {
            for (item in saved) {
                val values = ContentValues().apply {
                    put("id", item.id); put("kind", kind); put("row_key", item.rowKey); put("hash", item.hash); put("at", item.at)
                }
                db.insertWithOnConflict("synced", null, values, SQLiteDatabase.CONFLICT_REPLACE)
            }
            for (id in deleted) db.delete("synced", "id = ?", arrayOf(id))
            db.setTransactionSuccessful()
        } finally {
            db.endTransaction()
        }
    }

    /** False when the command was seen before. */
    fun begin(id: String): Boolean {
        val values = ContentValues().apply { put("id", id); put("state", "started"); put("at", System.currentTimeMillis()) }
        return writableDatabase.insertWithOnConflict("commands", null, values, SQLiteDatabase.CONFLICT_IGNORE) != -1L
    }

    fun attach(id: String, rowKey: String) = change(id) { put("row_key", rowKey); put("state", "stored") }
    fun finish(id: String, state: String, error: String? = null) = change(id) { put("state", state); put("error", error) }
    fun reported(id: String, state: String) = change(id) { put("reported", state) }

    private fun change(id: String, values: ContentValues.() -> Unit) {
        writableDatabase.update("commands", ContentValues().apply(values), "id = ?", arrayOf(id))
    }

    fun command(id: String): Command? = commands("id = ?", arrayOf(id)).firstOrNull()
    fun commands(where: String, args: Array<String> = emptyArray()): List<Command> = buildList {
        readableDatabase.rawQuery("SELECT id, state, reported, error, row_key FROM commands WHERE $where", args).use {
            while (it.moveToNext()) add(Command(it.getString(0), it.getString(1), it.getString(2), it.getString(3), it.getString(4)))
        }
    }

    fun clear() {
        writableDatabase.delete("synced", null, null)
        writableDatabase.delete("commands", null, null)
    }

    fun clearSynced() { writableDatabase.delete("synced", null, null) }
}

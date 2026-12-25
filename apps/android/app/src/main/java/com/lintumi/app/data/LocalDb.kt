package com.lintumi.app.data

import android.content.ContentValues
import android.content.Context
import android.database.sqlite.SQLiteDatabase
import android.database.sqlite.SQLiteOpenHelper
import com.lintumi.app.core.SimColor
import com.lintumi.app.core.SimLine

/** What the server already has, what was done for each remote command, and the phone's lines. Holds no message text. */
class LocalDb(context: Context) : SQLiteOpenHelper(context, "sync.db", null, 2) {
    override fun onCreate(db: SQLiteDatabase) {
        db.execSQL("CREATE TABLE synced (id TEXT PRIMARY KEY, kind TEXT NOT NULL, row_key TEXT NOT NULL, hash TEXT NOT NULL, at INTEGER NOT NULL)")
        db.execSQL("CREATE TABLE commands (id TEXT PRIMARY KEY, state TEXT NOT NULL, reported TEXT, error TEXT, row_key TEXT, at INTEGER NOT NULL)")
        createSims(db)
    }

    override fun onUpgrade(db: SQLiteDatabase, oldVersion: Int, newVersion: Int) {
        if (oldVersion < 2) createSims(db)
    }

    /** The rows are kept in order of first seen. */
    private fun createSims(db: SQLiteDatabase) = db.execSQL(
        "CREATE TABLE sims (position INTEGER PRIMARY KEY, subscription INTEGER NOT NULL, slot INTEGER, label TEXT, carrier TEXT, " +
            "sim_number TEXT, typed_number TEXT, color TEXT NOT NULL)",
    )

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

    fun sims(): List<SimLine> = buildList {
        val columns = "subscription, slot, label, carrier, sim_number, typed_number, color"
        readableDatabase.rawQuery("SELECT $columns FROM sims ORDER BY position", null).use {
            while (it.moveToNext()) {
                add(
                    SimLine(
                        it.getInt(0), if (it.isNull(1)) null else it.getInt(1), it.getString(2), it.getString(3), it.getString(4), it.getString(5),
                        SimColor.of(it.getString(6)),
                    ),
                )
            }
        }
    }

    fun saveSims(lines: List<SimLine>) {
        val db = writableDatabase
        db.beginTransaction()
        try {
            db.delete("sims", null, null)
            lines.forEachIndexed { index, line ->
                val values = ContentValues().apply {
                    put("position", index); put("subscription", line.subscriptionId); put("slot", line.slot); put("label", line.label)
                    put("carrier", line.carrier); put("sim_number", line.simNumber); put("typed_number", line.typedNumber); put("color", line.color.wire)
                }
                db.insertOrThrow("sims", null, values)
            }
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

    /** The lines stay: they belong to the phone, not to the account. */
    fun clear() {
        writableDatabase.delete("synced", null, null)
        writableDatabase.delete("commands", null, null)
    }

    fun clearSynced() { writableDatabase.delete("synced", null, null) }
}

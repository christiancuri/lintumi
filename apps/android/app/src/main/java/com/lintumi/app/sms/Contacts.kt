package com.lintumi.app.sms

import android.Manifest
import android.content.Context
import android.content.pm.PackageManager
import android.database.ContentObserver
import android.net.Uri
import android.provider.ContactsContract.CommonDataKinds.Phone
import android.provider.ContactsContract.PhoneLookup
import androidx.core.net.toUri
import com.lintumi.app.core.ContactHit
import java.util.concurrent.ConcurrentHashMap

class Contacts(private val context: Context) {
    data class Entry(val name: String?, val photo: Uri?)

    private val cache = ConcurrentHashMap<String, Entry>()
    @Volatile private var observing = false

    private fun allowed(): Boolean {
        if (context.checkSelfPermission(Manifest.permission.READ_CONTACTS) != PackageManager.PERMISSION_GRANTED) return false
        if (!observing) {
            observing = true
            context.contentResolver.registerContentObserver(Phone.CONTENT_URI, true, object : ContentObserver(null) {
                override fun onChange(selfChange: Boolean) = cache.clear()
            })
        }
        return true
    }

    fun lookup(address: String): Entry {
        if (address.isBlank() || address.any(Char::isLetter) || !allowed()) return Entry(null, null)
        return cache.getOrPut(address) {
            val uri = Uri.withAppendedPath(PhoneLookup.CONTENT_FILTER_URI, Uri.encode(address))
            context.contentResolver.query(uri, arrayOf(PhoneLookup.DISPLAY_NAME, PhoneLookup.PHOTO_URI), null, null, null)?.use {
                if (it.moveToFirst()) Entry(it.getString(0), it.getString(1)?.toUri()) else null
            } ?: Entry(null, null)
        }
    }

    fun search(text: String): List<ContactHit> {
        if (!allowed()) return emptyList()
        val uri = if (text.isBlank()) Phone.CONTENT_URI else Uri.withAppendedPath(Phone.CONTENT_FILTER_URI, Uri.encode(text))
        val hits = mutableListOf<ContactHit>()
        val columns = arrayOf(Phone.DISPLAY_NAME, Phone.NUMBER, Phone.PHOTO_URI)
        context.contentResolver.query(uri, columns, null, null, Phone.SORT_KEY_PRIMARY)?.use {
            while (it.moveToNext() && hits.size < 200) {
                val number = it.getString(1) ?: continue
                hits += ContactHit(it.getString(0) ?: number, number, it.getString(2)?.toUri())
            }
        }
        return hits.distinctBy { hit -> hit.name to hit.address.filter { it.isDigit() || it == '+' } }
    }
}

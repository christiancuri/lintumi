package com.lintumi.app.ui

import android.content.Context
import androidx.core.content.edit
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update

/** Unsent text per conversation. It is kept on disk, so it also survives a restart. */
class DraftStore(context: Context, name: String = "drafts") {
    private val prefs = context.applicationContext.getSharedPreferences(name, Context.MODE_PRIVATE)
    private val state = MutableStateFlow(
        prefs.all.mapNotNull { (thread, text) -> thread.toLongOrNull()?.let { id -> (text as? String)?.let { id to it } } }.toMap(),
    )
    val drafts: StateFlow<Map<Long, String>> = state.asStateFlow()

    operator fun get(threadId: Long): String = state.value[threadId].orEmpty()

    operator fun set(threadId: Long, text: String) {
        if (text.isBlank()) {
            state.update { it - threadId }
            prefs.edit { remove(threadId.toString()) }
        } else {
            state.update { it + (threadId to text) }
            prefs.edit { putString(threadId.toString(), text) }
        }
    }
}

package com.lintumi.app.sync

import com.lintumi.app.data.Api
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.launch

/** While the app is on screen: commands run as soon as they are made, and what changes here goes up at once. */
class Live(private val remote: Remote, private val api: Api, private val changes: Flow<Unit>) {
    suspend fun run() = remote.gates.map { it.open }.distinctUntilChanged().collectLatest { open ->
        if (!open) return@collectLatest
        coroutineScope {
            launch { changes.collect { remote.trigger() } }
            stream()
        }
    }

    private suspend fun stream(): Nothing = coroutineScope {
        var wait = 1_000L
        while (true) {
            quietly {
                api.listen(
                    onOpen = { wait = 1_000L; remote.trigger() },
                    onEvent = { event -> if (event == "change") launch { quietly { remote.commandsNow() } } },
                )
            }
            delay(wait)
            wait = (wait * 2).coerceAtMost(60_000L)
        }
        @Suppress("UNREACHABLE_CODE") error("Never ends")
    }
}

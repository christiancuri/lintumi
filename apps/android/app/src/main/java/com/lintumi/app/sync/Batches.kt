package com.lintumi.app.sync

/**
 * Splits what goes up so that every batch can finish: it is saved only when complete, and the server takes
 * [maxFiles] uploads many times a minute, but not without end. One item with more files than that goes alone.
 */
internal fun <T> batches(items: List<T>, maxItems: Int, maxFiles: Int, files: (T) -> Int): List<List<T>> {
    val all = mutableListOf<MutableList<T>>()
    var used = 0
    for (item in items) {
        val count = files(item)
        val last = all.lastOrNull()
        if (last == null || last.size == maxItems || (count > 0 && used > 0 && used + count > maxFiles)) {
            all += mutableListOf(item)
            used = count
        } else {
            last += item
            used += count
        }
    }
    return all
}

package com.lintumi.app.ui.format

import android.content.Context
import android.text.format.DateFormat
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalContext
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.lifecycle.repeatOnLifecycle
import com.lintumi.app.R
import java.text.SimpleDateFormat
import java.time.Instant
import java.time.ZoneId
import java.util.Date
import java.util.Locale
import kotlinx.coroutines.delay

internal enum class DayKind { Today, Yesterday, ThisWeek, ThisYear, Older }

internal fun dayKind(at: Long, now: Long, zone: ZoneId): DayKind {
    val day = Instant.ofEpochMilli(at).atZone(zone).toLocalDate()
    val today = Instant.ofEpochMilli(now).atZone(zone).toLocalDate()
    return when {
        !day.isBefore(today) -> DayKind.Today
        day == today.minusDays(1) -> DayKind.Yesterday
        day.isAfter(today.minusDays(7)) -> DayKind.ThisWeek
        day.year == today.year -> DayKind.ThisYear
        else -> DayKind.Older
    }
}

/** Dates and times in the app's language, following the phone's 12 or 24 hour choice. */
class Times(private val context: Context) {
    private val locale: Locale = context.resources.configuration.locales[0]
    private val clock = DateFormat.getTimeFormat(context)

    fun clock(at: Long): String = clock.format(Date(at))

    /** Inbox: "14:32", "Wed", "Dec 19". */
    fun inbox(at: Long, now: Long): String = when (dayKind(at, now, ZoneId.systemDefault())) {
        DayKind.Today -> clock(at)
        DayKind.Yesterday, DayKind.ThisWeek -> pattern("EEE", at).trimEnd('.')
        DayKind.ThisYear -> pattern("MMMd", at)
        DayKind.Older -> pattern("yMd", at)
    }

    /** Line between days: "Today", "Wednesday", "December 19". */
    fun day(at: Long, now: Long): String = when (dayKind(at, now, ZoneId.systemDefault())) {
        DayKind.Today -> context.getString(R.string.today)
        DayKind.Yesterday -> context.getString(R.string.yesterday)
        DayKind.ThisWeek -> pattern("EEEE", at).replaceFirstChar { it.titlecase(locale) }
        DayKind.ThisYear -> pattern("MMMMd", at)
        DayKind.Older -> pattern("yMMMMd", at)
    }

    /** "just now", "5 min ago", then the clock or the date. */
    fun ago(at: Long, now: Long): String {
        val minutes = ((now - at) / 60_000).toInt()
        return when {
            minutes < 1 -> context.getString(R.string.time_now)
            minutes < 60 -> context.resources.getQuantityString(R.plurals.time_minutes_ago, minutes, minutes)
            else -> inbox(at, now)
        }
    }

    /** "active now", "active 12 minutes ago", "active on December 19". */
    fun active(at: Long?, now: Long): String {
        if (at == null) return context.getString(R.string.device_never)
        val minutes = (now - at) / 60_000
        return when {
            minutes < 2 -> context.getString(R.string.device_active_now)
            minutes < 60 -> quantity(R.plurals.device_active_minutes, minutes)
            minutes < 24 * 60 -> quantity(R.plurals.device_active_hours, minutes / 60)
            else -> context.getString(R.string.device_active_on, pattern("MMMMd", at))
        }
    }

    fun capitalized(text: String) = text.replaceFirstChar { it.titlecase(locale) }

    private fun quantity(id: Int, n: Long) = context.resources.getQuantityString(id, n.toInt(), n.toInt())

    private fun pattern(skeleton: String, at: Long): String =
        SimpleDateFormat(DateFormat.getBestDateTimePattern(locale, skeleton), locale).format(Date(at))
}

@Composable
fun rememberTimes(): Times {
    val context = LocalContext.current
    val configuration = LocalConfiguration.current
    return remember(context, configuration) { Times(context) }
}

/** The current time, moving on every 30 seconds while the screen is visible. */
@Composable
fun rememberNow(): Long {
    val owner = LocalLifecycleOwner.current
    val now by produceState(System.currentTimeMillis(), owner) {
        owner.lifecycle.repeatOnLifecycle(Lifecycle.State.STARTED) {
            while (true) {
                value = System.currentTimeMillis()
                delay(30_000)
            }
        }
    }
    return now
}

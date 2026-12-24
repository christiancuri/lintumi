package com.lintumi.app.ui.format

import java.time.LocalDateTime
import java.time.ZoneId
import org.junit.Assert.assertEquals
import org.junit.Test

class FormatTest {
    private val zone = ZoneId.of("America/Sao_Paulo")
    private fun at(year: Int, month: Int, day: Int, hour: Int) = LocalDateTime.of(year, month, day, hour, 0).atZone(zone).toInstant().toEpochMilli()

    @Test
    fun `codes are split only when they are digits`() {
        assertEquals("482 913", displayCode("482913"))
        assertEquals("482 913", displayCode("482-913"))
        assertEquals("1234 5678", displayCode("12345678"))
        assertEquals("7305", displayCode("7305"))
        assertEquals("AB12CD", displayCode("AB12CD"))
    }

    @Test
    fun `tells numbers, short codes and names apart`() {
        assertEquals(true, isPhoneNumber("+55 11 5550-0118"))
        assertEquals(false, isPhoneNumber("PIXWAVE"))
        assertEquals(false, isPhoneNumber("+1"))
        assertEquals(true, isShortCode("5550"))
        assertEquals(false, isShortCode("+5550"))
        assertEquals(false, isShortCode("1155500118"))
    }

    @Test
    fun `days follow the calendar, not 24 hours`() {
        val now = at(2026, 12, 24, 1)
        assertEquals(DayKind.Today, dayKind(at(2026, 12, 24, 0), now, zone))
        assertEquals(DayKind.Yesterday, dayKind(at(2026, 12, 23, 23), now, zone))
        assertEquals(DayKind.ThisWeek, dayKind(at(2026, 12, 18, 12), now, zone))
        // Seven days ago has the same weekday name as today, so it needs a date.
        assertEquals(DayKind.ThisYear, dayKind(at(2026, 12, 17, 12), now, zone))
        assertEquals(DayKind.Older, dayKind(at(2025, 12, 31, 12), now, zone))
    }
}

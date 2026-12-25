package com.lintumi.app.core

import org.junit.Assert.assertEquals
import org.junit.Test

class SimsTest {
    private fun line(id: Int, slot: Int?, label: String? = null, carrier: String? = null, number: String? = null) =
        SimLine(id, slot, label, carrier, simNumber = number)
    private fun names(vararg lines: SimLine) = lines.map { simName(it, lines.toList()) }

    @Test
    fun `a line reads as its label, else its carrier, else its slot`() {
        assertEquals(listOf("Work · 0009"), names(line(1, 1, "Work", "Claro", "+1 555 010-0009")))
        assertEquals(listOf("Claro · 0009"), names(line(1, 1, null, "Claro", "+15550100009")))
        assertEquals(listOf("Claro"), names(line(1, 1, " ", "Claro")))
        assertEquals(listOf("SIM 2"), names(line(1, 2)))
        assertEquals(listOf("SIM"), names(line(1, null)))
    }

    @Test
    fun `only lines in the phone that read the same say their slot`() {
        assertEquals(listOf("Claro · SIM 1", "Claro · SIM 2"), names(line(1, 1, carrier = "Claro"), line(2, 2, carrier = "Claro")))
        assertEquals(listOf("Claro · 0001", "Claro · 0002"), names(line(1, 1, null, "Claro", "+15550100001"), line(2, 2, null, "Claro", "+15550100002")))
        assertEquals(listOf("Claro", "Claro"), names(line(1, 1, carrier = "Claro"), line(2, null, carrier = "Claro")))
    }

    @Test
    fun `the composer keeps to the conversation's line while it is in the phone`() {
        val book = SimBook(listOf(line(1, 2), line(2, 1), line(3, null)))
        assertEquals(1, book.choose(null, 1)?.subscriptionId)
        assertEquals(2, book.choose(2, 1)?.subscriptionId)
        // Gone, so the first slot.
        assertEquals(2, book.choose(3, 3)?.subscriptionId)
        assertEquals(null, SimBook(listOf(line(1, 1), line(3, null))).choose(null, 3))
    }

    @Test
    fun `new lines get colors in order, and one taken out stays`() {
        val first = mergeSims(emptyList(), listOf(FoundSim(8, 2, "Vivo", null), FoundSim(7, 1, "Claro", "+15550100001")), emptySet())
        assertEquals(listOf(7 to SimColor.Blue, 8 to SimColor.Violet), first.map { it.subscriptionId to it.color })
        val named = first.map { if (it.subscriptionId == 7) it.copy(label = "Work", typedNumber = "123") else it }
        val next = mergeSims(named, listOf(FoundSim(9, 1, null, null), FoundSim(8, 2, null, null)), emptySet())
        assertEquals(listOf(null, 2, 1), next.map { it.slot })
        assertEquals(listOf("Work", "Claro", "123"), next[0].run { listOf(label, carrier, number) })
        // The system went quiet about it, which erases nothing.
        assertEquals("Vivo", next[1].carrier)
        assertEquals(SimColor.Pink, next[2].color)
        assertEquals(next, mergeSims(next, listOf(FoundSim(9, 1, null, null), FoundSim(8, 2, null, null)), emptySet()))
    }

    @Test
    fun `a new line does not take the color of one in the phone`() {
        val known = listOf(line(1, 1).copy(color = SimColor.Violet))
        assertEquals(SimColor.Pink, mergeSims(known, listOf(FoundSim(1, 1, null, null), FoundSim(2, 2, null, null)), emptySet())[1].color)
    }

    @Test
    fun `a slot that is still starting is not empty`() {
        val known = listOf(line(1, 1), line(2, 2))
        assertEquals(known, mergeSims(known, emptyList(), setOf(1, 2)))
        assertEquals(listOf(null, 2), mergeSims(known, emptyList(), setOf(2)).map { it.slot })
    }

    @Test
    fun `a name that says nothing is not a carrier`() {
        assertEquals("Claro", carrierOf("Claro", "Mine", "Roaming"))
        assertEquals("Mine", carrierOf("", "Mine", "Vivo"))
        for (generic in listOf("eSIM", "SIM 1", "CARD 1", "sim2", "", null)) assertEquals("Vivo", carrierOf(null, generic, "Vivo"))
        assertEquals(null, carrierOf(null, "eSIM", ""))
    }

    @Test
    fun `a number is checked lightly`() {
        for (good in listOf("+55 11 5555-0134", "(555) 010-0001", "123")) assertEquals(good, true, isSimNumber(good))
        for (bad in listOf("12", "my number", "1234567890123456")) assertEquals(bad, false, isSimNumber(bad))
    }
}

package com.lintumi.app.mms

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class MmsBodyTest {
    @Test
    fun namesAreSafe() {
        assertEquals("passwd", safeName("../../etc/passwd", 0, "application/x"))
        assertEquals("a_b.jpg", safeName("C:\\x\\a b.jpg", 0, "image/jpeg"))
        assertEquals("f_rias.jpg", safeName("f\u00e9rias", 0, "image/jpeg"))
        assertEquals("part3.png", safeName("\u00e9\u00e9", 2, "image/png"))
        assertEquals("part1.txt", safeName(null, 0, "text/plain"))
        assertEquals("part1", safeName("..", 0, "x/y"))
    }

    @Test
    fun namesAreUnique() {
        assertEquals(listOf("a.jpg", "2-a.jpg", "b.jpg", "3-a.jpg"), uniqueNames(listOf("a.jpg", "a.jpg", "b.jpg", "a.jpg")))
        assertEquals(3, uniqueNames(listOf("a", "2-a", "a")).toSet().size)
    }

    @Test
    fun conversationLeavesTheOwnerOut() {
        val own = { number: String -> number == "+15550100002" }
        assertEquals(listOf("+15550100001"), otherPeople("+15550100001", listOf("+15550100002"), emptyList(), own))
        assertEquals(
            listOf("+15550100001", "+15550100003"),
            otherPeople("+15550100001", listOf("+15550100002", "+15550100003"), emptyList(), own),
        )
        // The SIM does not know its number: a single receiver is still the owner.
        assertEquals(listOf("+15550100001"), otherPeople("+15550100001", listOf("+15550100002"), emptyList()) { false })
        assertEquals(emptyList<String>(), otherPeople(null, listOf("+15550100002"), emptyList(), own))
    }

    @Test
    fun smilShowsEveryPart() {
        val text = MmsPart("text/plain", ByteArray(0), contentLocation = "text.txt")
        val photo = MmsPart("image/jpeg", ByteArray(0), contentLocation = "a.jpg")
        val card = MmsPart("text/x-vcard", ByteArray(0), contentLocation = "c.vcf")
        val smil = smilFor(listOf(text, photo, card)).text
        for (name in listOf("text.txt", "a.jpg", "c.vcf")) assertTrue(name in smil)
        assertEquals(2, Regex("<par ").findAll(smil).count())
        assertEquals(1, Regex("<par ").findAll(smilFor(listOf(text)).text).count())
    }
}

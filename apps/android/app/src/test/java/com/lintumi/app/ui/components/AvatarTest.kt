package com.lintumi.app.ui.components

import org.junit.Assert.assertEquals
import org.junit.Test

class AvatarTest {
    @Test
    fun `initials come from the first and last name`() {
        assertEquals("MS", initialsOf("Marina Sales"))
        assertEquals("DA", initialsOf("Dad"))
        assertEquals("CH", initialsOf("Clínica Horizonte"))
        assertEquals(null, initialsOf("+55 11 5550-0142"))
    }

    @Test
    fun `only people get a color and only fresh codes get orange`() {
        assertEquals(AvatarTone.Grey, avatarTone("Correio Express", person = false, freshCode = false))
        assertEquals(AvatarTone.Grey, avatarTone("+55 11 5550-0142", person = true, freshCode = false))
        assertEquals(AvatarTone.Code, avatarTone("Banco Aurora", person = false, freshCode = true))
        assertEquals(false, avatarTone("Marina Sales", person = true, freshCode = false) in listOf(AvatarTone.Grey, AvatarTone.Code))
    }
}

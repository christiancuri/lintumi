package com.lintumi.app.ui.setup

import org.junit.Assert.assertEquals
import org.junit.Test

class SetupStateTest {
    @Test
    fun `the SMS role comes first and cannot be skipped`() {
        assertEquals(SetupStep.Sms, SetupState(emptySet()).next(SetupStep.entries.toSet()))
    }

    @Test
    fun `contacts are only asked for when the role did not bring them`() {
        assertEquals(false, SetupStep.Contacts in SetupState(emptySet()).steps)
        assertEquals(true, SetupStep.Contacts in SetupState(setOf(SetupStep.Sms)).steps)
        assertEquals(false, SetupStep.Contacts in SetupState(setOf(SetupStep.Sms, SetupStep.Contacts)).steps)
    }

    @Test
    fun `skipped steps are passed over until nothing is left`() {
        val state = SetupState(setOf(SetupStep.Sms, SetupStep.Contacts))
        assertEquals(SetupStep.Notifications, state.next(emptySet()))
        assertEquals(SetupStep.Background, state.next(setOf(SetupStep.Notifications)))
        assertEquals(null, state.next(setOf(SetupStep.Notifications, SetupStep.Background)))
    }
}

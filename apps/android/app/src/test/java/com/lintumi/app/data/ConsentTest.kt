package com.lintumi.app.data

import androidx.datastore.preferences.core.booleanPreferencesKey
import androidx.datastore.preferences.core.intPreferencesKey
import androidx.datastore.preferences.core.preferencesOf
import com.lintumi.app.core.CONSENT_VERSION
import com.lintumi.app.core.Consent
import com.lintumi.app.sync.SyncGate
import kotlinx.serialization.json.Json
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Test

class ConsentTest {
    private val version = intPreferencesKey("consent_version")
    private val agreed = booleanPreferencesKey("consent_agreed")

    @Test
    fun `only a yes to the current text counts`() {
        assertEquals(true, Consent.answer(agreed = true).given)
        assertEquals(false, Consent.answer(agreed = false).given)
        assertEquals(false, Consent().given)
        assertEquals(false, Consent(CONSENT_VERSION - 1, agreed = true).given)
    }

    @Test
    fun `a no is remembered, and a new text asks again`() {
        assertEquals(true, preferencesOf(version to CONSENT_VERSION, agreed to false).toSettings().consent.answered)
        assertEquals(false, preferencesOf(version to CONSENT_VERSION - 1, agreed to true).toSettings().consent.answered)
    }

    @Test
    fun `an update from 0_3_0 keeps the account and pauses sync until the answer`() {
        val settings = preferencesOf(booleanPreferencesKey("setup_done") to true).toSettings()
        assertEquals(true, settings.setupDone)
        assertEquals(false, settings.consent.answered)

        val stored = """{"installId":"phone","refreshToken":"token","email":"marina@example.com",
            "bundle":{"epoch":2,"keys":{"1":"a","2":"b"},"convKey":"c"},"deviceKeys":{"mac":"key"}}"""
        val secrets = Json.decodeFromString(Secrets.serializer(), stored)
        assertNotNull(secrets.bundle)
        assertEquals(mapOf("mac" to "key"), secrets.deviceKeys)
        assertEquals(null, secrets.linked)

        val paused = SyncGate(secrets.refreshToken != null, settings.consent.given, secrets.linked)
        assertEquals(false, paused.open || paused.pending)
        // After a yes the phone asks the server for its devices, and goes on.
        val asking = paused.copy(consented = true)
        assertEquals(true, asking.pending && !asking.open)
        assertEquals(true, asking.copy(linked = true).open)
    }
}

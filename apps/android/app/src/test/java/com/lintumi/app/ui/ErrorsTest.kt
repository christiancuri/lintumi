package com.lintumi.app.ui

import com.lintumi.app.R
import com.lintumi.app.core.AppException
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
import org.junit.Test

class ErrorsTest {
    @Test
    fun `known codes win over the fallback, unknown ones and crashes use it`() = runTest {
        assertEquals(null, runCatchingApp { })
        assertEquals(R.string.error_network, runCatchingApp(R.string.send_failed) { throw AppException("network") })
        assertEquals(R.string.send_failed, runCatchingApp(R.string.send_failed) { throw AppException("new_code") })
        assertEquals(R.string.error_unknown, runCatchingApp { error("bug") })
    }

    @Test
    fun `an email with a password is told apart from a taken one`() {
        assertEquals(R.string.error_use_password, errorText("use_password"))
        assertEquals(R.string.error_email_taken, errorText("email_taken"))
        assertEquals(R.string.error_google, errorText("google_disabled"))
    }

    @Test
    fun `a cancelled screen is not an error`() {
        assertThrows(CancellationException::class.java) { runTest { runCatchingApp { throw CancellationException() } } }
    }
}

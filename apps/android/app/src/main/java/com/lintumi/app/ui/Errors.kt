package com.lintumi.app.ui

import androidx.annotation.StringRes
import com.lintumi.app.R
import com.lintumi.app.core.AppException
import kotlinx.coroutines.CancellationException

/** Turns an [AppException] code from docs/api.md into text. Unknown codes get a general message. */
@StringRes
fun errorText(code: String, @StringRes fallback: Int = R.string.error_unknown): Int = when (code) {
    "network" -> R.string.error_network
    "bad_qr" -> R.string.error_bad_qr
    "invalid_credentials" -> R.string.error_credentials
    "invalid_password" -> R.string.error_password
    "email_taken" -> R.string.error_email_taken
    "use_password" -> R.string.error_use_password
    "invalid_google_token" -> R.string.error_google_account
    "google_no_account" -> R.string.error_google_none
    "google_failed", "google_disabled" -> R.string.error_google
    "registration_closed" -> R.string.error_registration_closed
    "invalid_request" -> R.string.error_invalid_input
    "rate_limited" -> R.string.error_rate_limited
    "pairing_not_found", "pairing_used" -> R.string.error_pairing_expired
    "device_limit" -> R.string.error_device_limit
    "unauthorized", "token_expired", "invalid_refresh_token", "session_revoked" -> R.string.error_session
    "attachment_too_large", "message_too_large" -> R.string.error_attachment_large
    "attachment_unreadable" -> R.string.error_attachment_unreadable
    "too_many_recipients" -> R.string.error_too_many_recipients
    "sim_missing" -> R.string.error_sim_missing
    else -> fallback
}

/** Runs [block] and returns the text for its failure, or null when it worked. */
suspend fun runCatchingApp(@StringRes fallback: Int = R.string.error_unknown, block: suspend () -> Unit): Int? = try {
    block()
    null
} catch (e: CancellationException) {
    throw e
} catch (e: AppException) {
    errorText(e.code, fallback)
} catch (_: Exception) {
    fallback
}

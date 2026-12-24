package com.lintumi.app.ui

import android.content.Context
import androidx.credentials.CredentialManager
import androidx.credentials.CustomCredential
import androidx.credentials.GetCredentialRequest
import androidx.credentials.exceptions.GetCredentialCancellationException
import androidx.credentials.exceptions.GetCredentialException
import androidx.credentials.exceptions.NoCredentialException
import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential
import com.google.android.libraries.identity.googleid.GoogleIdTokenParsingException
import com.lintumi.app.BuildConfig
import com.lintumi.app.core.AppException
import com.lintumi.app.ui.format.findActivity
import java.util.UUID

/** False in a build without an OAuth client. */
val hasGoogleSignIn: Boolean get() = BuildConfig.GOOGLE_WEB_CLIENT_ID.isNotEmpty()

/** Lets the user pick a Google account. Returns its ID token, or null when they closed the sheet. */
suspend fun googleIdToken(context: Context): String? {
    // The sheet needs an activity to show itself on.
    val activity = context.findActivity() ?: throw AppException("google_failed")
    // The nonce makes Google create a token now: deleting an account does not take an old one.
    val option = GetSignInWithGoogleOption.Builder(BuildConfig.GOOGLE_WEB_CLIENT_ID).setNonce(UUID.randomUUID().toString()).build()
    try {
        val request = GetCredentialRequest.Builder().addCredentialOption(option).build()
        val credential = CredentialManager.create(activity).getCredential(activity, request).credential
        if (credential !is CustomCredential || credential.type != GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL) {
            throw AppException("google_failed")
        }
        return GoogleIdTokenCredential.createFrom(credential.data).idToken
    } catch (_: GetCredentialCancellationException) {
        return null
    } catch (_: NoCredentialException) {
        throw AppException("google_no_account")
    } catch (_: GetCredentialException) {
        throw AppException("google_failed")
    } catch (_: GoogleIdTokenParsingException) {
        throw AppException("google_failed")
    }
}

package com.lintumi.app.sync

/** Decides what may leave the phone, and what has to run for it. Everything that talks about texts asks here first. */
data class SyncGate(
    val signedIn: Boolean,
    /** The user agreed on the consent screen, to its current text. */
    val consented: Boolean,
    /** A browser or a computer is linked. Null until the server was asked. */
    val linked: Boolean?,
    /** The server still waits for a reset or for new keys. Neither holds any text. */
    val unfinished: Boolean = false,
) {
    /** Texts, contacts and attachments may go up, and commands may run. */
    val open: Boolean get() = signedIn && consented && linked == true

    /** Something is left to do in the background, if only to ask whether a device is linked. */
    val pending: Boolean get() = signedIn && (unfinished || (consented && linked != false))
}

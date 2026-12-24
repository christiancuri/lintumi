package com.lintumi.app.mms

import android.content.Context
import android.net.Uri
import androidx.core.content.FileProvider
import com.lintumi.app.R
import java.io.File

/** Its own class, because the manifest allows each provider class only once. */
class MmsFileProvider : FileProvider(R.xml.mms_paths)

/**
 * PDU files shared with the system MMS service. A file also marks a transfer as running: it exists from the request
 * until the result, and its age tells when to stop waiting for one, even after the process was killed.
 */
internal class MmsFiles(private val context: Context) {
    private val folder = File(context.filesDir, "mms")

    fun incoming(rowId: Long) = File(folder, "in-$rowId.pdu")
    fun outgoing(rowId: Long) = File(folder, "out-$rowId.pdu")
    fun acknowledgement(rowId: Long) = File(folder, "ack-$rowId.pdu")

    fun write(file: File, bytes: ByteArray) {
        folder.mkdirs()
        file.writeBytes(bytes)
        file.setLastModified(System.currentTimeMillis())
    }

    fun uri(file: File): Uri = FileProvider.getUriForFile(context, "${context.packageName}.mms", file)

    /** Milliseconds left before a running transfer counts as lost; 0 when none is running. */
    fun timeLeft(file: File): Long {
        if (!file.exists()) return 0
        return (file.lastModified() + PATIENCE - System.currentTimeMillis()).coerceIn(0, PATIENCE)
    }

    fun age(file: File): Long = System.currentTimeMillis() - file.lastModified()

    fun cleanUp() {
        folder.listFiles()?.filter { age(it) > KEEP }?.forEach { it.delete() }
    }

    private companion object {
        const val PATIENCE = 15 * 60_000L
        const val KEEP = 24 * 60 * 60_000L
    }
}

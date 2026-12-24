package com.lintumi.app.mms

private val extensions = mapOf(
    "image/jpeg" to "jpg", "image/png" to "png", "image/gif" to "gif", "image/webp" to "webp", "image/heic" to "heic",
    "video/mp4" to "mp4", "video/3gpp" to "3gp", "audio/amr" to "amr", "audio/mpeg" to "mp3", "audio/mp4" to "m4a",
    "audio/aac" to "aac", "audio/ogg" to "ogg", "text/x-vcard" to "vcf", "text/vcard" to "vcf", "text/plain" to "txt",
    "text/html" to "html", "application/pdf" to "pdf", "application/smil" to "smil",
)

/** A file name that is safe on disk, in a PDU and in SMIL, whatever the sender called it. */
internal fun safeName(raw: String?, index: Int, mime: String): String {
    val base = raw.orEmpty().substringAfterLast('/').substringAfterLast('\\')
        .replace(Regex("[^A-Za-z0-9._-]+"), "_").trimStart('.').takeLast(60)
    val name = if (base.any(Char::isLetterOrDigit)) base else "part${index + 1}"
    val extension = extensions[mime]
    return if ('.' in name || extension == null) name else "$name.$extension"
}

internal fun uniqueNames(names: List<String>): List<String> {
    val used = mutableSetOf<String>()
    return names.map { name ->
        generateSequence(1) { it + 1 }.map { if (it == 1) name else "$it-$name" }.first(used::add)
    }
}

/** One slide per attachment, the text on the first. Some phones show nothing without it. */
internal fun smilFor(parts: List<MmsPart>): MmsPart {
    val text = parts.firstOrNull { it.mime == Pdu.TEXT_PLAIN }?.let { "<text src=\"${it.contentLocation}\" region=\"Text\"/>" }.orEmpty()
    val media = parts.filter { it.mime != Pdu.TEXT_PLAIN }.map {
        when (it.mime.substringBefore('/')) {
            "image" -> "<img src=\"${it.contentLocation}\" region=\"Image\"/>"
            "video" -> "<video src=\"${it.contentLocation}\" region=\"Image\"/>"
            "audio" -> "<audio src=\"${it.contentLocation}\"/>"
            else -> "<ref src=\"${it.contentLocation}\"/>"
        }
    }
    val slides = if (media.isEmpty()) listOf(text) else media.mapIndexed { index, item -> if (index == 0) item + text else item }
    val body = slides.joinToString("") { "<par dur=\"5000ms\">$it</par>" }
    val layout = "<root-layout/>" +
        "<region id=\"Image\" top=\"0\" left=\"0\" height=\"80%\" width=\"100%\" fit=\"meet\"/>" +
        "<region id=\"Text\" top=\"80%\" left=\"0\" height=\"20%\" width=\"100%\" fit=\"scroll\"/>"
    val smil = "<smil><head><layout>$layout</layout></head><body>$body</body></smil>"
    return MmsPart(Pdu.SMIL, smil.toByteArray(), MmsCharsets.UTF_8, "smil.xml", "smil", "smil.xml")
}

/** Everyone in the conversation except the owner of the phone. */
internal fun otherPeople(from: String?, to: List<String>, cc: List<String>, isOwner: (String) -> Boolean): List<String> {
    val receivers = (to + cc).distinct()
    // A single receiver is the owner, even when the SIM does not know its own number.
    val others = if (receivers.size <= 1) emptyList() else receivers.filterNot(isOwner)
    return (listOfNotNull(from) + others).distinct()
}

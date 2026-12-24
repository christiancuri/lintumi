package com.lintumi.app.mms

/** The MMS messages this app reads or writes (OMA-TS-MMS_ENC). Times are seconds since the epoch. */
internal sealed interface MmsPdu

internal data class NotificationInd(
    val transactionId: String,
    val contentLocation: String,
    val from: String?,
    val subject: String?,
    val size: Long?,
    val expiresAt: Long?,
) : MmsPdu

internal data class RetrieveConf(
    val messageId: String?,
    val transactionId: String?,
    val from: String?,
    val to: List<String>,
    val cc: List<String>,
    val subject: String?,
    val sentAt: Long?,
    /** Null when the MMSC left it out, which means success. */
    val retrieveStatus: Int?,
    val contentType: String,
    val parts: List<MmsPart>,
) : MmsPdu

internal data class SendConf(val responseStatus: Int?, val messageId: String?) : MmsPdu

internal data class SendReq(
    val transactionId: String,
    val sentAt: Long,
    val to: List<String>,
    val parts: List<MmsPart>,
)

/** [data] is already free of any transfer encoding. */
internal class MmsPart(
    val mime: String,
    val data: ByteArray,
    /** IANA MIBenum number; null when the part does not say. */
    val charset: Int? = null,
    val name: String? = null,
    val contentId: String? = null,
    val contentLocation: String? = null,
) {
    val text: String get() = MmsCharsets.decode(data, charset)
}

internal object Pdu {
    const val BCC = 0x81
    const val CC = 0x82
    const val CONTENT_LOCATION = 0x83
    const val CONTENT_TYPE = 0x84
    const val DATE = 0x85
    const val DELIVERY_REPORT = 0x86
    const val EXPIRY = 0x88
    const val FROM = 0x89
    const val MESSAGE_CLASS = 0x8A
    const val MESSAGE_ID = 0x8B
    const val MESSAGE_TYPE = 0x8C
    const val MMS_VERSION = 0x8D
    const val MESSAGE_SIZE = 0x8E
    const val PRIORITY = 0x8F
    const val READ_REPORT = 0x90
    const val RESPONSE_STATUS = 0x92
    const val STATUS = 0x95
    const val SUBJECT = 0x96
    const val TO = 0x97
    const val TRANSACTION_ID = 0x98
    const val RETRIEVE_STATUS = 0x99

    const val TYPE_SEND_REQ = 0x80
    const val TYPE_SEND_CONF = 0x81
    const val TYPE_NOTIFICATION_IND = 0x82
    const val TYPE_NOTIFYRESP_IND = 0x83
    const val TYPE_RETRIEVE_CONF = 0x84

    const val VERSION_1_2 = 0x12
    const val YES = 0x80
    const val NO = 0x81
    const val ADDRESS_PRESENT = 0x80
    const val INSERT_ADDRESS = 0x81
    const val ABSOLUTE_TIME = 0x80
    const val RELATIVE_TIME = 0x81
    const val CLASS_PERSONAL = 0x80
    const val PRIORITY_NORMAL = 0x81

    /** Success, for both Response-Status and Retrieve-Status. */
    const val STATUS_OK = 0x80
    const val STATUS_RETRIEVED = 0x81
    /** From here on, a Retrieve-Status is a permanent failure. */
    const val PERMANENT_FAILURE = 0xE0

    const val MULTIPART_RELATED = "application/vnd.wap.multipart.related"
    const val MULTIPART_ALTERNATIVE = "application/vnd.wap.multipart.alternative"
    const val SMIL = "application/smil"
    const val TEXT_PLAIN = "text/plain"

    /** WSP assigned content types; the index is the code. */
    val contentTypes: List<String> = listOf(
        "*/*", "text/*", "text/html", TEXT_PLAIN, "text/x-hdml", "text/x-ttml", "text/x-vcalendar", "text/x-vcard",
        "text/vnd.wap.wml", "text/vnd.wap.wmlscript", "text/vnd.wap.wta-event", "multipart/*", "multipart/mixed",
        "multipart/form-data", "multipart/byteranges", "multipart/alternative", "application/*", "application/java-vm",
        "application/x-www-form-urlencoded", "application/x-hdmlc", "application/vnd.wap.wmlc",
        "application/vnd.wap.wmlscriptc", "application/vnd.wap.wta-eventc", "application/vnd.wap.uaprof",
        "application/vnd.wap.wtls-ca-certificate", "application/vnd.wap.wtls-user-certificate",
        "application/x-x509-ca-cert", "application/x-x509-user-cert", "image/*", "image/gif", "image/jpeg",
        "image/tiff", "image/png", "image/vnd.wap.wbmp", "application/vnd.wap.multipart.*",
        "application/vnd.wap.multipart.mixed", "application/vnd.wap.multipart.form-data",
        "application/vnd.wap.multipart.byteranges", MULTIPART_ALTERNATIVE, "application/xml", "text/xml",
        "application/vnd.wap.wbxml", "application/x-x968-cross-cert", "application/x-x968-ca-cert",
        "application/x-x968-user-cert", "text/vnd.wap.si", "application/vnd.wap.sic", "text/vnd.wap.sl",
        "application/vnd.wap.slc", "text/vnd.wap.co", "application/vnd.wap.coc", MULTIPART_RELATED,
    )
}

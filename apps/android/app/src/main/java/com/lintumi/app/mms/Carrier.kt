package com.lintumi.app.mms

import android.annotation.SuppressLint
import android.content.Context
import android.os.Build
import android.os.Bundle
import android.telephony.PhoneNumberUtils
import android.telephony.SmsManager
import android.telephony.SubscriptionManager
import android.telephony.TelephonyManager

internal data class CarrierLimits(
    val maxBytes: Int,
    val maxImageWidth: Int,
    val maxImageHeight: Int,
    val maxRecipients: Int,
    val appendTransactionId: Boolean,
    val answerAtContentLocation: Boolean,
)

/** What depends on the SIM. */
@SuppressLint("MissingPermission")
internal class Carrier(private val context: Context) {
    fun smsManager(subscriptionId: Int): SmsManager {
        val id = if (subscriptionId >= 0) subscriptionId else SmsManager.getDefaultSmsSubscriptionId()
        return if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
            context.getSystemService(SmsManager::class.java).createForSubscriptionId(id)
        } else {
            @Suppress("DEPRECATION")
            SmsManager.getSmsManagerForSubscriptionId(id)
        }
    }

    fun limits(subscriptionId: Int): CarrierLimits {
        // Never a reason to lose a message: without an answer the defaults do.
        val config: Bundle? = try {
            smsManager(subscriptionId).carrierConfigValues
        } catch (_: RuntimeException) {
            null
        }
        fun number(key: String, fallback: Int) = config?.getInt(key, 0)?.takeIf { it > 0 } ?: fallback
        return CarrierLimits(
            maxBytes = number(SmsManager.MMS_CONFIG_MAX_MESSAGE_SIZE, 300 * 1024),
            maxImageWidth = number(SmsManager.MMS_CONFIG_MAX_IMAGE_WIDTH, 640).coerceAtMost(MAX_SIDE),
            maxImageHeight = number(SmsManager.MMS_CONFIG_MAX_IMAGE_HEIGHT, 480).coerceAtMost(MAX_SIDE),
            maxRecipients = number(SmsManager.MMS_CONFIG_RECIPIENT_LIMIT, Int.MAX_VALUE),
            appendTransactionId = config?.getBoolean(SmsManager.MMS_CONFIG_APPEND_TRANSACTION_ID) ?: false,
            answerAtContentLocation = config?.getBoolean(SmsManager.MMS_CONFIG_NOTIFY_WAP_MMSC_ENABLED) ?: false,
        )
    }

    fun isActive(subscriptionId: Int): Boolean = subscriptionId >= 0 && attempt {
        context.getSystemService(SubscriptionManager::class.java).getActiveSubscriptionInfo(subscriptionId)
    } != null

    /** Null when neither the SIM nor the carrier says. */
    fun ownNumber(subscriptionId: Int): String? {
        val fromSim = attempt {
            @Suppress("DEPRECATION")
            context.getSystemService(TelephonyManager::class.java).createForSubscriptionId(subscriptionId).line1Number
        }
        if (!fromSim.isNullOrBlank() || Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU) return fromSim?.ifBlank { null }
        return attempt { context.getSystemService(SubscriptionManager::class.java).getPhoneNumber(subscriptionId) }?.ifBlank { null }
    }

    fun isSameNumber(first: String, second: String): Boolean {
        @Suppress("DEPRECATION")
        return '@' !in first && PhoneNumberUtils.compare(first, second)
    }

    private fun <T> attempt(read: () -> T): T? = try {
        read()
    } catch (_: SecurityException) {
        null
    }

    private companion object {
        /** Keeps a decoded image within reasonable memory. */
        const val MAX_SIDE = 4096
    }
}

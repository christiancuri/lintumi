package com.lintumi.app.sms

import android.content.Context
import android.telephony.PhoneNumberUtils
import android.telephony.TelephonyManager
import com.lintumi.app.R
import java.util.Locale

class Addresses(private val context: Context) {
    private val telephony = context.getSystemService(TelephonyManager::class.java)

    private val country: String
        get() = telephony.simCountryIso.ifEmpty { telephony.networkCountryIso }.ifEmpty { Locale.getDefault().country }.uppercase(Locale.ROOT)

    /** The form that ids are made from; see docs/api.md section 1. */
    fun normalize(address: String): String {
        val trimmed = address.trim()
        if (trimmed.any(Char::isLetter)) return trimmed.lowercase(Locale.ROOT)
        return PhoneNumberUtils.formatNumberToE164(trimmed, country) ?: trimmed
    }

    fun display(address: String): String =
        if (address.isBlank() || "UNKNOWN_SENDER" in address) context.getString(R.string.notify_unknown)
        else if (address.any(Char::isLetter)) address else PhoneNumberUtils.formatNumber(address, country) ?: address

    companion object {
        fun canReply(address: String) = address.none(Char::isLetter) && address.any(Char::isDigit)
        fun canCall(address: String) = canReply(address) && address.count(Char::isDigit) >= 7
    }
}

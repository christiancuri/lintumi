package com.lintumi.app.ui.format

import android.content.Context
import android.telephony.PhoneNumberUtils
import android.telephony.TelephonyManager
import java.util.Locale

/** "482913" reads better as "482 913". Codes with letters stay as they came. */
fun displayCode(code: String): String {
    val digits = code.filterNot { it == ' ' || it == '-' }
    return when {
        !digits.all { it.isDigit() } -> code
        digits.length == 6 -> digits.chunked(3).joinToString(" ")
        digits.length == 8 -> digits.chunked(4).joinToString(" ")
        else -> digits
    }
}

/** True for something a person could type as a number, with the usual separators. */
fun isPhoneNumber(text: String): Boolean =
    text.count { it.isDigit() } >= 3 && text.all { it.isDigit() || it in " +-().*#" }

fun isShortCode(address: String): Boolean = address.length in 3..6 && address.all { it.isDigit() }

fun formatAddress(context: Context, address: String): String {
    if (!isPhoneNumber(address) || isShortCode(address)) return address
    val phone = context.getSystemService(TelephonyManager::class.java)
    val region = phone?.simCountryIso?.ifBlank { null } ?: Locale.getDefault().country
    return PhoneNumberUtils.formatNumber(address, region.uppercase(Locale.ROOT)) ?: address
}

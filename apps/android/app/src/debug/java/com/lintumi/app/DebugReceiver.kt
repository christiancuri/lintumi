package com.lintumi.app

import android.annotation.SuppressLint
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.os.Build
import android.telephony.SubscriptionManager
import android.util.Log
import com.lintumi.app.core.AppException
import com.lintumi.app.core.Consent
import com.lintumi.app.core.SimColor
import com.lintumi.app.sms.async

/** Drives the account from adb, for end-to-end tests. Debug builds only; the caller needs DUMP, which adb has. */
class DebugReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        if (intent.getStringExtra("do") == "own") {
            // Read by the test script only: the phone's own numbers, so tests never text anyone else.
            resultData = context.container.sims.book.value.inPhone.joinToString(";") { "${it.slot}=${ownNumber(context, it.subscriptionId)}" }
        } else {
            drive(context, intent)
        }
    }

    @SuppressLint("MissingPermission")
    private fun ownNumber(context: Context, subscription: Int): String = runCatching {
        if (Build.VERSION.SDK_INT < 33) return ""
        context.getSystemService(SubscriptionManager::class.java).getPhoneNumber(subscription)
    }.getOrDefault("")

    private fun drive(context: Context, intent: Intent) = async(context) { container ->
        val remote = container.remote
        fun text(key: String) = intent.getStringExtra(key).orEmpty()
        val result = try {
            when (text("do")) {
                "register" -> remote.register(text("email"), text("password"))
                "login" -> remote.login(text("email"), text("password"))
                "link" -> remote.approve(remote.readPairing(text("qr")))
                "consent" -> container.settings.update { it.copy(consent = Consent.answer(text("agreed") != "false")) }
                "sync" -> remote.syncNow()
                "sim" -> container.sims.book.value.inPhone.find { "${it.slot}" == text("slot") }?.let {
                    container.sims.edit(it.subscriptionId, text("label").ifEmpty { null }, text("number").ifEmpty { null }, SimColor.of(text("color")))
                }
                "unlink" -> { remote.refreshDevices(); remote.devices.value.forEach { remote.unlink(it.id) } }
                "status" -> {
                    val store = container.store
                    val days = container.settings.settings.value.historyDays
                    val since = System.currentTimeMillis() - days * 86_400_000L
                    val sms = store.sms("date >= ?", arrayOf("$since"))
                    val mms = store.mms("date >= ?", arrayOf("${since / 1000}"))
                    Log.i("lintumi", "default ${store.isDefaultApp}, days $days, sms ${store.sms().size}/${sms.size}, mms ${mms.size}, " +
                        "sims ${container.sims.book.value.inPhone.size}/${container.sims.book.value.all.size}, not downloaded ${mms.count { it.download != null }}")
                }
                "signout" -> remote.signOut()
            }
            "ok"
        } catch (error: AppException) {
            error.code
        }
        Log.i("lintumi", "debug ${text("do")}: $result, devices ${remote.devices.value.size}")
    }
}

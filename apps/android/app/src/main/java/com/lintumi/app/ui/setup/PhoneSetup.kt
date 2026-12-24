package com.lintumi.app.ui.setup

import android.Manifest
import android.app.role.RoleManager
import android.content.Context
import android.content.pm.PackageManager
import android.os.Build
import android.os.PowerManager
import androidx.core.content.ContextCompat

/** What the phone already allows. Asked again every time the screen comes back. */
interface PhoneSetup {
    fun isDefaultSms(context: Context): Boolean
    fun missing(context: Context, step: SetupStep): Array<String>
    fun runsInBackground(context: Context): Boolean
}

object SystemPhoneSetup : PhoneSetup {
    override fun isDefaultSms(context: Context): Boolean {
        val roles = context.getSystemService(RoleManager::class.java)
        return roles.isRoleAvailable(RoleManager.ROLE_SMS) && roles.isRoleHeld(RoleManager.ROLE_SMS)
    }

    override fun missing(context: Context, step: SetupStep): Array<String> = when (step) {
        SetupStep.Notifications -> if (Build.VERSION.SDK_INT >= 33) listOf(Manifest.permission.POST_NOTIFICATIONS) else emptyList()
        SetupStep.Contacts -> listOf(
            Manifest.permission.READ_CONTACTS, Manifest.permission.READ_PHONE_STATE, Manifest.permission.READ_PHONE_NUMBERS,
        )
        else -> emptyList()
    }.filter { ContextCompat.checkSelfPermission(context, it) != PackageManager.PERMISSION_GRANTED }.toTypedArray()

    override fun runsInBackground(context: Context): Boolean =
        context.getSystemService(PowerManager::class.java).isIgnoringBatteryOptimizations(context.packageName)
}

enum class SetupStep(val required: Boolean = false) { Sms(required = true), Notifications, Contacts, Background }

data class SetupState(val done: Set<SetupStep>) {
    /**
     * The SMS role brings contacts and phone access with it, so that step only shows when the
     * role is there and the access is not.
     */
    val steps: List<SetupStep>
        get() = SetupStep.entries.filter { it != SetupStep.Contacts || (SetupStep.Sms in done && it !in done) }

    /** Null when everything is done or put off. */
    fun next(skipped: Set<SetupStep>): SetupStep? =
        steps.firstOrNull { it !in done && (it.required || it !in skipped) }
}

fun PhoneSetup.read(context: Context) = SetupState(
    buildSet {
        if (isDefaultSms(context)) add(SetupStep.Sms)
        if (missing(context, SetupStep.Notifications).isEmpty()) add(SetupStep.Notifications)
        if (missing(context, SetupStep.Contacts).isEmpty()) add(SetupStep.Contacts)
        if (runsInBackground(context)) add(SetupStep.Background)
    },
)

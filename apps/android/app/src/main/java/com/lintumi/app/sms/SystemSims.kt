package com.lintumi.app.sms

import android.Manifest
import android.annotation.SuppressLint
import android.content.Context
import android.content.pm.PackageManager
import android.telephony.SubscriptionManager
import android.telephony.TelephonyManager
import androidx.core.content.ContextCompat
import com.lintumi.app.core.FoundSim
import com.lintumi.app.core.SimBook
import com.lintumi.app.core.SimColor
import com.lintumi.app.core.SimLine
import com.lintumi.app.core.SimRepository
import com.lintumi.app.core.carrierOf
import com.lintumi.app.core.mergeSims
import com.lintumi.app.data.LocalDb
import com.lintumi.app.mms.Carrier
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.withContext
import java.util.concurrent.atomic.AtomicBoolean

/** Remembers every line the phone has had. The ICCID is never read. */
class SystemSims(
    private val context: Context,
    private val db: LocalDb,
    /** The system says that a SIM changed. */
    private val onSystemChange: () -> Unit,
    /** The user changed a line: linked devices should know. */
    private val onEdited: () -> Unit,
) : SimRepository {
    override val book = MutableStateFlow(SimBook(db.sims()))
    private val carrier = Carrier(context)
    private val lock = Any()
    private val watching = AtomicBoolean()

    /** Reads the SIMs again. True when something is different. */
    fun refresh(): Boolean {
        if (context.checkSelfPermission(Manifest.permission.READ_PHONE_STATE) != PackageManager.PERMISSION_GRANTED) return false
        watch()
        return synchronized(lock) {
            val (found, loading) = read()
            save(mergeSims(book.value.all, found, loading))
        }
    }

    override suspend fun edit(subscriptionId: Int, label: String?, number: String?, color: SimColor): Unit = withContext(Dispatchers.IO) {
        val changed = synchronized(lock) {
            save(
                book.value.all.map {
                    if (it.subscriptionId != subscriptionId) it
                    else it.copy(label = label, typedNumber = number.takeIf { typed -> typed != it.simNumber }, color = color)
                },
            )
        }
        if (changed) onEdited()
    }

    private fun save(next: List<SimLine>): Boolean {
        if (next == book.value.all) return false
        db.saveSims(next)
        book.value = SimBook(next)
        return true
    }

    @SuppressLint("MissingPermission")
    private fun read(): Pair<List<FoundSim>, Set<Int>> {
        val phone = context.getSystemService(TelephonyManager::class.java)
        val active = context.getSystemService(SubscriptionManager::class.java).activeSubscriptionInfoList.orEmpty()
        val found = active.map { info ->
            val sim = phone.createForSubscriptionId(info.subscriptionId)
            FoundSim(
                info.subscriptionId, info.simSlotIndex + 1,
                carrierOf(sim.simCarrierIdName?.toString()?.ifBlank { null } ?: sim.simOperatorName, info.displayName?.toString(), sim.networkOperatorName),
                carrier.ownNumber(info.subscriptionId),
            )
        }
        val slots = book.value.inPhone.mapNotNull { it.slot }
        return found to slots.filter { phone.getSimState(it - 1) == TelephonyManager.SIM_STATE_UNKNOWN }.toSet()
    }

    private fun watch() {
        if (!watching.compareAndSet(false, true)) return
        // Android 10 makes the listener's handler from the thread it is created on.
        ContextCompat.getMainExecutor(context).execute {
            val listener = object : SubscriptionManager.OnSubscriptionsChangedListener() {
                override fun onSubscriptionsChanged() = onSystemChange()
            }
            @Suppress("DEPRECATION")
            context.getSystemService(SubscriptionManager::class.java).addOnSubscriptionsChangedListener(listener)
        }
    }
}

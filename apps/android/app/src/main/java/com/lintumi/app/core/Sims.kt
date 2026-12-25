package com.lintumi.app.core

/** Names from the contract; each client picks its own shades. */
enum class SimColor {
    Blue, Violet, Pink, Green, Gray;

    val wire: String get() = name.lowercase()

    companion object {
        /** In order of first seen. Gray is only for who picks it. */
        val Defaults = listOf(Blue, Violet, Pink, Green)
        fun of(wire: String) = entries.firstOrNull { it.wire == wire } ?: Gray
    }
}

/** A line this phone has seen. It stays after its SIM is taken out, because old texts name it. */
data class SimLine(
    /** Android's number for the SIM. It never leaves the phone. */
    val subscriptionId: Int,
    /** From 1; null when it is not in the phone. */
    val slot: Int?,
    /** The name the user gave it. */
    val label: String? = null,
    val carrier: String? = null,
    /** What the SIM says. Many do not know their number. */
    val simNumber: String? = null,
    /** What the user typed. It wins. */
    val typedNumber: String? = null,
    val color: SimColor = SimColor.Blue,
) {
    val number: String? get() = typedNumber ?: simNumber
}

/** The same rule in every client, see "SIMs" in docs/api.md. [all] is only for telling apart two that read the same. */
fun simName(line: SimLine, all: List<SimLine>): String {
    val name = name(line)
    val twin = line.slot != null && all.any { it.subscriptionId != line.subscriptionId && it.slot != null && name(it) == name }
    return if (twin) "$name · SIM ${line.slot}" else name
}

private fun name(line: SimLine): String {
    val name = line.label?.ifBlank { null } ?: line.carrier?.ifBlank { null } ?: line.slot?.let { "SIM $it" } ?: "SIM"
    val digits = line.number.orEmpty().filter(Char::isDigit).takeLast(4)
    return if (digits.isEmpty()) name else "$name · $digits"
}

/** The lines, as the screens and notifications ask for them. */
data class SimBook(val all: List<SimLine> = emptyList()) {
    val inPhone: List<SimLine> = all.filter { it.slot != null }.sortedBy { it.slot }

    fun find(subscriptionId: Int?): SimLine? = all.find { it.subscriptionId == subscriptionId }

    /** The line of a text. Null with a single one, which needs no name, and for a text older than its record. */
    fun of(message: Message): SimLine? = if (all.size < 2) null else find(message.subscriptionId)

    fun name(line: SimLine): String = simName(line, all)

    /** For inside a sentence, where the dot would split it: "to Claro 1234". */
    fun shortName(line: SimLine): String = name(line).replace(" · ", " ")

    /** Which line a new text leaves by: the one picked, else the one last used here, else the first. Null when there is no choice. */
    fun choose(picked: Int?, lastUsed: Int?): SimLine? {
        if (inPhone.size < 2) return null
        return inPhone.find { it.subscriptionId == picked } ?: inPhone.find { it.subscriptionId == lastUsed } ?: inPhone.first()
    }
}

/** A SIM as the system describes it now. Null is "it does not say", which never erases what was known. */
data class FoundSim(val subscriptionId: Int, val slot: Int, val carrier: String?, val number: String?)

/**
 * Brings the record up to date, in order of first seen. [loading] has the slots that are still starting: a line there is not
 * taken for gone, or every restart would send all of them twice.
 */
fun mergeSims(known: List<SimLine>, found: List<FoundSim>, loading: Set<Int>): List<SimLine> {
    val now = found.associateBy { it.subscriptionId }
    val taken = found.map { it.slot }.toSet()
    val old = known.map { line ->
        val sim = now[line.subscriptionId]
        when {
            sim != null -> line.copy(slot = sim.slot, carrier = sim.carrier ?: line.carrier, simNumber = sim.number ?: line.simNumber)
            line.slot in loading && line.slot !in taken -> line
            else -> line.copy(slot = null)
        }
    }
    val ids = known.map { it.subscriptionId }.toSet()
    return found.filter { it.subscriptionId !in ids }.sortedBy { it.slot }.fold(old) { all, sim ->
        // The next color, unless the user gave it to a line that is in the phone.
        val used = all.filter { it.slot != null }.map { it.color }
        val next = List(SimColor.Defaults.size) { SimColor.Defaults[(all.size + it) % SimColor.Defaults.size] }
        val color = next.firstOrNull { it !in used } ?: next.first()
        all + SimLine(sim.subscriptionId, sim.slot, carrier = sim.carrier, simNumber = sim.number, color = color)
    }
}

private val GenericName = Regex("(e-?sim|sim( card)?|card|chip|cart[aã]o( sim)?)?[ -]*\\d*", RegexOption.IGNORE_CASE)

/** The SIM's own carrier, else the name given in the system settings unless it says nothing ("eSIM"), else the network. */
fun carrierOf(operator: String?, displayName: String?, network: String?): String? =
    operator?.trim()?.ifEmpty { null }
        ?: displayName?.trim()?.takeUnless(GenericName::matches)
        ?: network?.trim()?.ifEmpty { null }

const val MAX_SIM_LABEL = 24

/** Light on purpose: it is only shown, never dialed. */
fun isSimNumber(text: String): Boolean = text.count(Char::isDigit) in 3..15 && text.all { it.isDigit() || it in " +-()./" }

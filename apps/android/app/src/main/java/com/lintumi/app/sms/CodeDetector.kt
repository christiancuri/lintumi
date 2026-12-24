package com.lintumi.app.sms

import java.text.Normalizer

/** Finds a one-time code in a text. Pure: nothing leaves the phone. */
object CodeDetector {
    private val keyword = Regex(
        "\\b(otp|pin|token|2fa|mfa|senha|password|passcode|codigo|code|cod|verif\\w*|autentic\\w*|authent\\w*|" +
            "confirmacao|confirmation|login|log in|sign in|one[- ]time|clave)\\b",
    )
    private val candidate = Regex("(?<![\\p{L}\\p{N}])(?:[A-Z]{1,3}-)?(\\d{3}[ -]\\d{3}|[A-Z0-9]{4,8})(?![\\p{L}\\p{N}])")
    private val notBefore = Regex(
        "(r\\$|us\\$|\\$|€|£|final|ending|cartao|card|pedido|order|protocolo|protocol|conta|account|cep|cpf|cnpj|" +
            "tel|telefone|phone|ligue|call|valor|cupom|coupon|promo|desconto|agencia|fatura|invoice)[\\s:.#nº°*x-]*$",
    )
    private val notAfter = Regex("^\\s*(reais|brl|usd|eur|min\\b|minutos|minutes|horas|hours|dias|days|pontos|points|mb|gb|km|%|h\\b)")
    private const val NEAR = 60

    fun find(text: String): String? {
        val folded = fold(text)
        if (folded.length != text.length) return null
        val keys = keyword.findAll(folded).map { it.range }.toList()
        if (keys.isEmpty()) return null
        return candidate.findAll(text).mapNotNull { match ->
            val group = match.groups[1] ?: return@mapNotNull null
            val start = match.range.first
            val end = match.range.last + 1
            if (group.value.none(Char::isDigit) || !cleanEdges(text, start, end)) return@mapNotNull null
            if (notBefore.containsMatchIn(folded.substring(maxOf(0, start - 24), start))) return@mapNotNull null
            if (notAfter.containsMatchIn(folded.substring(end))) return@mapNotNull null
            val distance = keys.minOf { if (it.last < start) start - it.last else if (it.first >= end) (it.first - end) + 15 else 0 }
            if (distance > NEAR) return@mapNotNull null
            distance to group.value.filter(Char::isLetterOrDigit)
        }.minByOrNull { it.first }?.second
    }

    /** Dates, times, amounts, links and handles have these characters glued to the number. */
    private fun cleanEdges(text: String, start: Int, end: Int): Boolean {
        val before = text.getOrNull(start - 1)
        val after = text.getOrNull(end)
        if (before != null && before in "$€£/\\_+@=&?*") return false
        if (before != null && before in ":,.-" && text.getOrNull(start - 2)?.isLetterOrDigit() == true) return false
        if (after != null && after in "%/\\_@+=") return false
        return !(after != null && after in ":,.-" && text.getOrNull(end + 1)?.isLetterOrDigit() == true)
    }

    private fun fold(text: String): String = buildString(text.length) {
        for (char in text) {
            append(if (char.code < 128) char.lowercaseChar() else Normalizer.normalize(char.toString(), Normalizer.Form.NFD)[0].lowercaseChar())
        }
    }
}

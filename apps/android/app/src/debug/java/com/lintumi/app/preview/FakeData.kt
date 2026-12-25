package com.lintumi.app.preview

import android.net.Uri
import com.lintumi.app.R
import com.lintumi.app.core.Attachment
import com.lintumi.app.core.ContactHit
import com.lintumi.app.core.Conversation
import com.lintumi.app.core.Download
import com.lintumi.app.core.Message
import com.lintumi.app.core.MessageKind
import com.lintumi.app.core.MessageStatus
import com.lintumi.app.core.SimColor
import com.lintumi.app.core.SimLine
import com.lintumi.app.ui.setup.read

/** Everything here is invented. The numbers come from ranges kept for fiction or do not exist. */
internal class FakeData(private val now: Long, portuguese: Boolean, picture: Uri?) {
    private val pt = portuguese
    private var nextId = 1L
    private fun t(en: String, br: String) = if (pt) br else en
    private fun minutes(n: Int) = now - n * 60_000L
    private fun days(n: Int, plusMinutes: Int = 0) = now - n * 86_400_000L + plusMinutes * 60_000L

    private class Thread(val id: Long, val title: String, val addresses: List<String>, val canReply: Boolean = true, val unread: Int = 0, val sim: Int = 1)

    private fun Thread.got(at: Long, body: String, code: String? = null, from: String = addresses.first(), files: List<Attachment> = emptyList()) =
        Message(kindOf(files), nextId++, id, addresses, from, body, at, MessageStatus.Received, true, sim, files, code, subscriptionId = sim)

    private fun Thread.sent(at: Long, body: String, status: MessageStatus = MessageStatus.Delivered) =
        Message(MessageKind.Sms, nextId++, id, addresses, null, body, at, status, true, sim, subscriptionId = sim)

    private fun kindOf(files: List<Attachment>) = if (files.isEmpty()) MessageKind.Sms else MessageKind.Mms

    private val marina = Thread(1, "Marina Sales", listOf("+551155500118"), unread = 2)
    private val bank = Thread(2, "Banco Aurora", listOf("5550"), canReply = false, unread = 1, sim = 2)
    private val dad = Thread(3, t("Dad", "Pai"), listOf("+551155500127"))
    private val pixwave = Thread(4, "Pixwave", listOf("PIXWAVE"), canReply = false)
    private val tomas = Thread(5, "Tomás Rey", listOf("+12025550143"), sim = 2)
    private val parcel = Thread(6, "Correio Express", listOf("CORREIOEXP"), canReply = false)
    private val stranger = Thread(7, "+55 11 5550-0142", listOf("+551155500142"))
    private val clinic = Thread(8, "Clínica Horizonte", listOf("+551155500190"))
    private val group = Thread(9, "Nora Webb, Ivo Prado", listOf("+12025550172", "+551155500165"))
    private val garage = Thread(10, "Fernhill Garage", listOf("+12025550119"))

    private val lena = Thread(11, "Lena Duarte", listOf("+12025550136"))

    private fun Thread.missing(at: Long, download: Download) = got(at, "").copy(kind = MessageKind.Mms, download = download)

    private val photo = picture?.let { listOf(Attachment(it, "image/png", "lake.png", 48_000)) }.orEmpty()
    private val pdf = picture?.let { listOf(Attachment(it, "application/pdf", "invoice-0042.pdf", 182_000)) }.orEmpty()

    val messages: List<Message> = listOf(
        marina.got(days(1, -90), t("Dinner tomorrow? Just us, nothing fancy", "Jantar amanhã? Só nós dois, nada demais")).copy(simSlot = 2, subscriptionId = 2),
        marina.sent(days(1, -70), t("Yes! Your place or mine?", "Sim! Na sua casa ou na minha?")),
        marina.got(minutes(58), t("Mine. I found the recipe your mother used to make", "Na minha. Achei a receita que sua mãe fazia")),
        marina.got(minutes(57), t("Can you bring the good olive oil?", "Você traz aquele azeite bom?")),
        marina.sent(minutes(41), t("Already in the bag", "Já está na bolsa")),
        marina.sent(minutes(40), t("Is 7 ok? I leave work at 6", "Pode ser às 7? Saio do trabalho às 6")),
        marina.got(minutes(1), t("Perfect, see you at 7 then", "Perfeito, até as 7 então")),
        bank.got(days(3), t("Banco Aurora: purchase of R$ 64,90 approved at Padaria Central.", "Banco Aurora: compra de R$ 64,90 aprovada em Padaria Central.")),
        bank.got(
            minutes(2),
            t("Banco Aurora: 482 913 is your access code. We never call to ask for it.", "Banco Aurora: 482 913 é seu código de acesso. Nunca ligamos para pedir."),
            code = "482913",
        ),
        dad.got(minutes(80), t("Did you book the tickets?", "Você comprou as passagens?")),
        pixwave.got(minutes(170), t("Use 7305 to sign in", "Use 7305 para entrar"), code = "7305"),
        tomas.got(minutes(300), t("Can you send me the address? https://example.com/map", "Me manda o endereço? https://example.com/map")),
        tomas.sent(minutes(290), t("I will send it tonight", "Mando hoje à noite")),
        parcel.got(minutes(320), t("Your parcel arrives today, 2 to 6 pm", "Sua encomenda chega hoje, das 14h às 18h")),
        stranger.got(days(2), t("Hi, is the bike still available?", "Oi, a bicicleta ainda está disponível?")),
        clinic.got(days(2, -30), t("Appointment Monday at 9:30. Reply YES", "Consulta segunda às 9h30. Responda SIM")),
        group.got(days(4), t("The lake this morning", "O lago hoje de manhã"), files = photo),
        group.got(days(4, 3), t("Wow! Who is driving on Saturday?", "Uau! Quem dirige no sábado?"), from = "+551155500165"),
        group.sent(days(4, 8), t("I can", "Eu posso")),
        garage.got(days(12), t("Here is the invoice", "Segue a nota fiscal"), files = pdf),
        garage.sent(days(12, 20), t("Thank you, paid just now", "Obrigado, acabei de pagar"), MessageStatus.Failed),
        lena.missing(days(6), Download.Gone),
        lena.missing(days(5), Download.Failed),
        lena.missing(days(5, 30), Download.Running),
    ).map { message -> if (isUnread(message)) message.copy(read = false) else message }

    private fun isUnread(message: Message) = !message.outgoing && when (message.threadId) {
        marina.id, bank.id -> now - message.at < 10 * 60_000L
        else -> false
    }

    val lines = listOf(
        SimLine(1, 1, t("Personal", "Pessoal"), "Claro", "+551155550134"),
        SimLine(2, 2, t("Work", "Trabalho"), "Vivo", "+15550100177", color = SimColor.Violet),
    )

    private val threads = listOf(marina, bank, dad, pixwave, tomas, parcel, stranger, clinic, group, garage, lena)

    val contacts: List<ContactHit> = threads
        .filter { it.addresses.size == 1 && it.canReply && it.title.first() != '+' }
        .map { ContactHit(it.title, it.addresses.first(), null) } +
        listOf(ContactHit("Nora Webb", "+12025550172", null), ContactHit("Ivo Prado", "+551155500165", null))

    fun conversation(threadId: Long, messages: List<Message>): Conversation? {
        val last = messages.filter { it.threadId == threadId }.maxByOrNull { it.at } ?: return null
        val thread = threads.find { it.id == threadId }
        val unread = messages.count { it.threadId == threadId && !it.read }
        return Conversation(
            threadId, last.addresses, thread?.title ?: last.addresses.joinToString(", "), null, last,
            // The inbox shows two unread texts from Marina, as in the design.
            if (unread > 0) maxOf(unread, thread?.unread ?: 0) else 0,
            thread?.canReply ?: true, (thread?.canReply ?: true) && last.addresses.size == 1,
        )
    }

    fun threadFor(addresses: List<String>): Long? = threads.find { it.addresses.toSet() == addresses.toSet() }?.id
    fun newId() = 1_000 + nextId++
}

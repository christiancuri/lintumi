#if DEBUG
import AppKit
import LintumiKit

/// Invented data, for screenshots and for working on the windows without a phone. Nothing here is real, and
/// neither the network nor the Keychain nor the user's settings are touched.
///
///     lintumi --demo [--window main|code|codes|contacts|new|offline|failed|sim-missing|reply|refused|link|menu|bird|bird-control]
///             [--window settings|settings-notifications|settings-notifications-off|settings-codes|settings-phone|about]
///             [--popup code|copied|link|waiting] [--lang en|pt-BR] [--theme light|dark] [--hidden-from-sharing]
@MainActor
struct Demo {
    static let isActive = CommandLine.arguments.contains("--demo")

    let model: AppModel
    private let backend: DemoBackend

    private static func value(_ name: String) -> String? {
        let arguments = CommandLine.arguments
        guard let index = arguments.firstIndex(of: name), index + 1 < arguments.count else { return nil }
        return arguments[index + 1]
    }

    static func launch() -> Demo? {
        guard isActive else { return nil }
        let suite = "com.lintumi.mac.demo"
        let defaults = UserDefaults(suiteName: suite) ?? .standard
        defaults.removePersistentDomain(forName: suite)
        let preferences = Preferences(defaults: defaults)
        preferences.language = value("--lang").flatMap(AppLanguage.init) ?? .system
        preferences.theme = value("--theme").flatMap(AppTheme.init) ?? .system
        // Off by default here, or the card would not be in the screenshot.
        preferences.hidesFromSharing = CommandLine.arguments.contains("--hidden-from-sharing")
        let model = AppModel(
            preferences: preferences, accounts: NoAccounts(), directory: URL.temporaryDirectory, notifier: NoNotifier()
        )
        let window = value("--window")
        if window == "settings-notifications-off" { model.notificationAccess = .refused }
        let isPortuguese = Localizer.shared.locale.language.languageCode == .portuguese
        let backend = DemoBackend(
            isPortuguese: isPortuguese, isOnline: window != "offline", failure: ["failed": "generic_failure", "sim-missing": "sim_missing"][window]
        )
        model.email = "marina@example.com"
        if window == "link" { model.phase = .unlinked } else { model.attach(backend, backend.events) }
        return Demo(model: model, backend: backend)
    }

    private static let panes: [String: SettingsPane] = [
        "settings": .general, "settings-notifications": .notifications, "settings-notifications-off": .notifications,
        "settings-codes": .codes, "settings-phone": .phone, "about": .about,
    ]

    func show(_ windows: Windows, _ statusItem: StatusItem) {
        if let popup = Self.value("--popup") { showPopup(popup) }
        guard let window = Self.value("--window") else { return }
        if window == "link" {
            // A code of the right size. It links to nothing.
            let id = String(repeating: "A", count: 22), key = String(repeating: "B", count: 87)
            model.linkState = .code(PairingLink(pairingID: id, publicKey: key, secret: Data(count: 32)))
            model.linking = Task {}
            return windows.showMain()
        }
        Task {
            await backend.start()
            if window == "refused" { await backend.refuseKey() }
            try? await Task.sleep(for: .milliseconds(300))
            if let pane = Self.panes[window] { return windows.showSettings(pane) }
            switch window {
            case "menu", "bird", "bird-control":
                NSApp.activate()
                try? await Task.sleep(for: .milliseconds(700))
                if window == "bird" { statusItem.click([.rightMouseDown, .rightMouseUp]) } else {
                    statusItem.click([.leftMouseDown, .leftMouseUp], window == "menu" ? [] : .control)
                }
            case "codes", "contacts":
                model.section = window == "codes" ? .codes : .contacts
                windows.showMain()
                model.select("ba")
            case "new":
                model.writeNew()
            case "code":
                windows.showMain()
                model.select("ba")
            case "reply":
                // As from a notification: it goes out with the line of the text, not with the one of the newest.
                windows.showMain()
                model.select("da")
                model.answer(NotificationAnswer(kind: .reply("Ok!"), noteID: "da-0", conversationID: "da"))
            default:
                windows.showMain()
                model.select("ms")
                if ["offline", "failed", "sim-missing"].contains(window) {
                    model.drafts["ms"] = Localizer.shared.locale.language.languageCode == .portuguese ? "Chego às 7" : "Leaving now"
                    model.current.map(model.reply)
                }
            }
        }
    }

    private func line(_ index: Int) -> Line {
        Line.named(DemoBackend.sims(isPortuguese: Localizer.shared.locale.language.languageCode == .portuguese))[index]
    }

    private func showPopup(_ kind: String) {
        let bank = model.source("Banco Aurora", sim: 1, line: line(0)), pixwave = model.source("Pixwave", sim: 2, line: line(1))
        let content: PopupCard.Content = switch kind {
        case "copied": model.copiedCard(bank)
        case "link": .init(kind: .link(URL(filePath: "/")), source: pixwave)
        case "waiting": .init(kind: .waiting, source: .init(text: L("Your phone is offline. The text to \("Marina") goes out when it is back.")))
        default: .init(kind: .code("482913"), source: bank)
        }
        model.popup.show(content, model.preferences) { model.popup.show(model.copiedCard(bank), model.preferences, duration: 3) }
    }
}

private struct NoAccounts: AccountStore {
    func load() -> Account? { nil }
    func save(_ account: Account) {}
    func delete() {}
}

/// Nothing of the demo goes to the notification center, and nothing asks for permission.
private final class NoNotifier: Notifier {
    var onAnswer: (NotificationAnswer) -> Void = { _ in }
    func ask() async -> NotificationAccess { .refused }
    func access() async -> NotificationAccess { CommandLine.arguments.contains("settings-notifications-off") ? .refused : .allowed }
    func show(_ note: TextNote) {}
    func remove(_ ids: Set<String>) {}
    func removeAll() {}
    func shown() async -> Set<String> { [] }
    func updateButtons() {}
}

/// Pretends to be the engine and the phone.
actor DemoBackend: Messaging {
    nonisolated let events: AsyncStream<SyncEvent>
    private let emit: AsyncStream<SyncEvent>.Continuation
    private let isPortuguese: Bool
    private let isOnline: Bool
    /// Why no text goes out.
    private let failure: String?
    private var messages: [PlainMessage] = []
    private var commands: [PlainCommand] = []
    private var people: [Person] = []
    private var readUpTo: [String: Int64] = [:]
    private var archivedAt: [String: Int64] = [:]

    init(isPortuguese: Bool, isOnline: Bool, failure: String?) {
        (events, emit) = AsyncStream.makeStream()
        self.isPortuguese = isPortuguese
        self.isOnline = isOnline
        self.failure = failure
    }

    func start() {
        fill()
        emit.yield(.connected(true))
        emit.yield(.phone(PhoneStatus(online: isOnline, lastSeenAt: Date().addingTimeInterval(-4800).milliseconds)))
        emit.yield(.synced(Date()))
        publish()
    }

    func refuseKey() { emit.yield(.keyRefused(true)) }

    private func publish() {
        emit.yield(.inbox(.build(
            messages: messages, people: people, commands: commands, sims: Self.sims(isPortuguese: isPortuguese), readUpTo: readUpTo, archivedAt: archivedAt
        )))
    }

    static func sims(isPortuguese: Bool) -> [String: SIMPayload] {
        [
            "sim-1": SIMPayload(slot: 1, label: isPortuguese ? "Pessoal" : "Personal", carrier: "Example", number: "+551155551234", color: .blue),
            "sim-2": SIMPayload(slot: 2, label: isPortuguese ? "Trabalho" : "Work", carrier: "Example", number: "+551155555678", color: .violet),
        ]
    }

    // MARK: - Messaging

    func send(to addresses: [String], body: String, sim: SIMChoice?) -> String {
        let id = UUID().uuidString.lowercased()
        // The invented day may be later than the clock.
        let now = max(Date().milliseconds, (messages.map(\.message.at).max() ?? 0) + 60_000)
        commands.append(PlainCommand(command: Command(
            id: id, type: .send, payload: "", state: .queued, errorCode: nil, messageId: nil, createdAt: now, expiresAt: 0, deviceId: "", seq: 0
        ), content: .send(SendPayload(addresses: addresses, body: body, sim: sim?.slot, simId: sim?.id)), isLocal: false))
        publish()
        if isOnline { Task { await deliver(id) } }
        return id
    }

    private func deliver(_ id: String) async {
        for state in failure != nil ? [CommandState.failed] : [.accepted, .sent, .delivered] {
            try? await Task.sleep(for: .milliseconds(failure != nil ? 100 : 700))
            guard let index = commands.firstIndex(where: { $0.command.id == id }) else { return }
            commands[index].command.state = state
            commands[index].command.errorCode = failure
            publish()
        }
    }

    func cancel(command id: String) { dismiss(command: id) }

    func dismiss(command id: String) {
        commands.removeAll { $0.command.id == id }
        publish()
    }

    func markRead(conversation id: String) {
        readUpTo[id] = Date().milliseconds
        publish()
    }

    func delete(conversation id: String) {
        messages.removeAll { $0.message.conversationId == id }
        publish()
    }

    func delete(message id: String) {
        messages.removeAll { $0.message.id == id }
        publish()
    }

    func setArchived(_ archived: Bool, conversation id: String) {
        archivedAt[id] = archived ? Date().milliseconds : nil
        publish()
    }

    func attachment(_ id: String) throws -> Data { throw URLError(.fileDoesNotExist) }

    // MARK: - Data

    /// Out: from the user. In: from the other side.
    private func add(
        _ id: String, _ address: String, _ hour: Int, _ minute: Int, daysAgo: Int = 0, unread: Int = 0, sim: Int = 1, _ texts: [(Direction, String)]
    ) {
        let day = Calendar.current.date(byAdding: .day, value: -daysAgo, to: Date()) ?? Date()
        let last = Calendar.current.date(bySettingHour: hour, minute: minute, second: 0, of: day) ?? day
        for (index, text) in texts.enumerated() {
            let at = last.addingTimeInterval(Double(index - texts.count + 1) * 60)
            messages.append(PlainMessage(
                message: Message(
                    id: "\(id)-\(index)", conversationId: id, direction: text.0, at: at.milliseconds, read: index < texts.count - unread,
                    status: text.0 == .incoming ? .received : .delivered, payload: "", seq: Int64(index)
                ),
                payload: MessagePayload(addresses: [address], from: text.0 == .incoming ? address : nil, body: text.1, sim: sim, simId: "sim-\(sim)")
            ))
        }
    }

    private func t(_ english: String, _ portuguese: String) -> String { isPortuguese ? portuguese : english }

    private func fill() {
        people = [
            Person(name: "Marina Sales", address: "+551155500118"), Person(name: t("Dad", "Pai"), address: "+551155500103"),
            Person(name: "Tomás Rey", address: "+552155500177"), Person(name: "Banco Aurora", address: "5550"), Person(name: "Pixwave", address: "5557"),
            Person(name: "Correio Express", address: "5552"), Person(name: "Clínica Horizonte", address: "5559"),
        ]
        add("ms", "+551155500118", 14, 32, unread: 2, [
            (.incoming, t("Dinner tonight? Just us, nothing fancy", "Jantar hoje? Só a gente, nada chique")),
            (.outgoing, t("Yes! Your place or mine?", "Bora! Na sua casa ou na minha?")),
            (.incoming, t("Mine. I found the recipe your mother used to make", "Na minha. Achei a receita que a sua mãe fazia")),
            (.incoming, t("Can you bring the good olive oil?", "Traz aquele azeite bom?")), (.outgoing, t("Already in the bag", "Já está na sacola")),
            (.outgoing, t("Is 7 ok? I leave work at 6", "Pode ser às 7? Saio do trabalho às 6")),
            (.incoming, t("Perfect, see you at 7 then", "Perfeito, até as 7 então")),
        ])
        add("ba", "5550", 14, 28, unread: 1, [
            (.incoming, t("Banco Aurora: purchase of R$ 64,90 approved at Padaria Central.", "Banco Aurora: compra de R$ 64,90 aprovada na Padaria Central.")),
            (.incoming, t("Banco Aurora: 482 913 is your access code. We never call to ask for it.",
                "Banco Aurora: 482 913 é seu código de acesso. Nunca ligamos para pedir.")),
        ])
        add("da", "+551155500103", 13, 10, sim: 2, [
            (.outgoing, t("Which weekend works for you?", "Qual fim de semana é melhor para você?")),
            (.incoming, t("The 16th. Did you book the tickets?", "O dia 16. Já comprou as passagens?")),
        ])
        // A conversation that went from one line to the other.
        for index in messages.indices where messages[index].message.id == "da-0" {
            messages[index].payload.sim = 1
            messages[index].payload.simId = "sim-1"
        }
        add("px", "5557", 11, 46, sim: 2, [(.incoming, t("Use 7305 to sign in to Pixwave. Your login code.", "Use o código 7305 para entrar na Pixwave."))])
        add("tr", "+552155500177", 10, 2, [
            (.incoming, t("Can you send me the floor plan?", "Me manda a planta do apartamento?")),
            (.outgoing, t("I will send it tonight", "Mando hoje à noite")),
        ])
        add("ce", "5552", 9, 15, [(.incoming, t("Your parcel arrives today, 2 to 6 pm", "Sua encomenda chega hoje, das 14h às 18h"))])
        add("un", "+551155500142", 16, 40, daysAgo: 2, [(.incoming, t("Hi, is the bike still available?", "Oi, a bicicleta ainda está à venda?"))])
        add("ch", "5559", 11, 5, daysAgo: 2, [
            (.incoming, t("Appointment Monday at 9:30. Reply YES to confirm", "Consulta segunda às 9:30. Responda SIM para confirmar")),
        ])
    }
}
#endif

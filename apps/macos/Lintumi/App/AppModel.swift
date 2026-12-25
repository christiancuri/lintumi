import AppKit
import LintumiKit
import Observation
import os

let log = Logger(subsystem: "com.lintumi.mac", category: "app")

enum Section: CaseIterable { case messages, codes, contacts, archive }

/// What the app shows and does. The sync engine works behind it, on its own.
@MainActor
@Observable
final class AppModel {
    enum Phase: Equatable { case starting, unlinked, linked }

    enum LinkState: Equatable {
        case preparing
        case code(PairingLink)
        case offline
    }

    /// Something that asks before it happens.
    enum Confirmation: Equatable {
        case deleteConversation(String), deleteMessage(String), unlink
    }

    let preferences: Preferences
    @ObservationIgnored let popup = PopupController()
    @ObservationIgnored let clipboard = CodeClipboard()
    @ObservationIgnored let accounts: any AccountStore
    @ObservationIgnored let directory: URL

    var phase = Phase.starting
    var linkState = LinkState.preparing
    /// The phone unlinked this Mac while it was in use.
    var wasUnlinked = false
    var email = ""

    var inbox = Inbox()
    var phone: PhoneStatus?
    var isConnected = false
    var syncedAt: Date?
    /// The server gave a key that may not be the phone's. Only linking again helps.
    var isKeyRefused = false

    var section = Section.messages
    var filter = InboxFilter.all
    var query = ""
    var selection: String?
    var isWritingNew = false
    var recipients: [Person] = []
    var drafts: [String: String] = [:]
    /// The chosen line of each conversation, by id.
    var lineChoices: [String: String] = [:]
    /// The same for a phone up to 0.3.0, which only knows SIM 1 and SIM 2.
    var simChoices: [String: Int] = [:]
    var notificationAccess = NotificationAccess.unknown
    var confirmation: Confirmation?
    /// Why the last action did not work.
    var notice: String?
    /// The code whose button says "Copied".
    var copiedID: String?
    var settingsPane = SettingsPane.general
    /// Changes to put the cursor in the search field.
    var searchFocus = 0
    @ObservationIgnored var isWindowKey = false
    @ObservationIgnored let images = NSCache<NSString, NSImage>()

    @ObservationIgnored let notifier: any Notifier
    /// The first texts are here.
    @ObservationIgnored var hasInbox = false
    /// Texts with a notification, and the ones that the summary counts.
    @ObservationIgnored var announced: Set<String> = []
    @ObservationIgnored var summary: Set<String> = []
    /// Notifications about replies that did not go out, with their conversation.
    @ObservationIgnored var failures: [String: String] = [:]
    /// Commands of replies written in a notification, until the phone has sent them.
    @ObservationIgnored var replies: Set<String> = []
    @ObservationIgnored var answers: [NotificationAnswer] = []

    @ObservationIgnored var messaging: (any Messaging)?
    @ObservationIgnored var engine: SyncEngine?
    @ObservationIgnored var running: Task<Void, Never>?
    @ObservationIgnored var linking: Task<Void, Never>?
    @ObservationIgnored private(set) var session = 0
    /// Linking runs only in front of somebody.
    @ObservationIgnored var isMainOpen = false
    @ObservationIgnored var showMain: () -> Void = {}
    @ObservationIgnored var showSettings: (SettingsPane?) -> Void = { _ in }

    init(preferences: Preferences, accounts: any AccountStore, directory: URL, notifier: any Notifier) {
        self.preferences = preferences
        self.accounts = accounts
        self.directory = directory
        self.notifier = notifier
        notifier.onAnswer = { [weak self] in self?.answer($0) }
    }

    // MARK: - Session

    func start() {
        do {
            if let account = try accounts.load() { connect(account) } else { phase = .unlinked }
        } catch {
            // The Keychain may be locked or refused. Never take that for "not linked" and throw the data away.
            log.error("cannot read the Keychain")
            phase = .unlinked
            notice = L("The Keychain did not open. Quit lintumi and open it again.")
        }
    }

    private func connect(_ account: Account) {
        do {
            let api = APIClient(server: preferences.server, transport: URLSessionTransport(), store: accounts, account: account)
            let engine = try SyncEngine(account: account, api: api, directory: directory)
            self.engine = engine
            email = account.email
            attach(engine, engine.events)
            running = Task { await engine.run() }
            findNotifications()
            askForNotifications()
        } catch {
            log.error("cannot open the local records")
            notice = L("Something went wrong. Try again.")
            phase = .unlinked
        }
    }

    /// Follows a source of events: the engine, or the demo.
    func attach(_ messaging: any Messaging, _ events: AsyncStream<SyncEvent>) {
        self.messaging = messaging
        phase = .linked
        wasUnlinked = false
        isKeyRefused = false
        session += 1
        Task { [weak self, session] in
            for await event in events {
                // What an unlinked account still had to say does not matter.
                guard let self, self.session == session else { return }
                handle(event)
            }
        }
    }

    func unlink() {
        Task {
            await engine?.unlink()
            forget()
            startLinking()
        }
    }

    private func forget() {
        session += 1
        running?.cancel()
        running = nil
        engine = nil
        messaging = nil
        inbox = Inbox()
        hasInbox = false
        phone = nil
        isConnected = false
        syncedAt = nil
        isKeyRefused = false
        selection = nil
        isWritingNew = false
        recipients = []
        drafts = [:]
        lineChoices = [:]
        simChoices = [:]
        query = ""
        email = ""
        images.removeAllObjects()
        popup.dismiss()
        forgetNotifications()
        phase = .unlinked
    }

    func wake() { Task { await engine?.reconnect() } }

    // MARK: - Linking

    /// Shows a code and waits for the phone, with a new one whenever it expires. Runs while the window is open.
    func startLinking() {
        guard phase == .unlinked, isMainOpen, linking == nil else { return }
        linkState = .preparing
        let linker = Linker(server: preferences.server, transport: URLSessionTransport(), store: accounts)
        linking = Task {
            defer { linking = nil }
            while !Task.isCancelled {
                do {
                    let offer = try await linker.offer(deviceName: Host.current().localizedName ?? "Mac")
                    linkState = .code(offer.link)
                    while Date() < offer.expiresAt - 5 {
                        try await Task.sleep(for: .seconds(2))
                        if let account = try await claim(linker, offer) {
                            connect(account)
                            return
                        }
                    }
                } catch is Linker.CodeSpent {
                    linkState = .preparing
                } catch {
                    guard !Task.isCancelled else { return }
                    linkState = .offline
                    try? await Task.sleep(for: .seconds(5))
                }
            }
        }
    }

    /// A network hiccup keeps the code on the screen: the phone may be about to scan it.
    private func claim(_ linker: Linker, _ offer: Linker.Offer) async throws -> Account? {
        do { return try await linker.claim(offer) } catch is URLError { return nil }
    }

    func stopLinking() {
        linking?.cancel()
        linking = nil
    }

    func use(server: String?) {
        preferences.customServer = server
        stopLinking()
        // The cancelled task clears itself first.
        Task {
            try? await Task.sleep(for: .milliseconds(50))
            startLinking()
        }
    }

    // MARK: - Events

    private func handle(_ event: SyncEvent) {
        switch event {
        case let .inbox(inbox): update(inbox)
        case let .phone(status): phone = status
        case let .connected(value): isConnected = value
        case let .synced(date): syncedAt = date
        case let .keyRefused(value): isKeyRefused = value
        case let .arrived(item, sender): arrived(item, sender: sender)
        case let .missed(items): notifyMissed(items)
        case .ended:
            forget()
            wasUnlinked = true
            startLinking()
        }
    }

    private func update(_ next: Inbox) {
        let old = inbox
        inbox = next
        // A text to a new number moves to the conversation that the phone made for it.
        if let selection, next.conversation(selection) == nil {
            let commands = Set(old.conversation(selection)?.items.compactMap(\.commandID) ?? [])
            let addresses = old.conversation(selection)?.addresses ?? []
            self.selection = commands.isEmpty ? nil : next.conversation(with: addresses)?.id
        }
        hasInbox = true
        markSelectionRead()
        clearNotifications()
        checkReplies()
        answerWaiting()
    }

    private func arrived(_ item: ChatItem, sender: String) {
        let source = source(sender, sim: item.sim, line: inbox.line(of: item)), place = place(item)
        if item.code != nil {
            if preferences.playsSound { CodeSound.play() }
            if preferences.copiesCodes {
                // Without the card nobody has seen it yet.
                copyCode(item, isSeen: preferences.showsCodes)
                if preferences.showsCodes { popup.show(copiedCard(source), preferences) }
            } else if preferences.showsCodes {
                showCode(item, source: source)
            }
        } else if place == .card, let url = LinkDetector.find(item.body) {
            popup.show(PopupCard.Content(kind: .link(url), source: source), preferences) { [weak self] in
                NSWorkspace.shared.open(url)
                self?.popup.dismiss()
            }
        }
        if place == .notification { notify(item, sender: sender, isSilent: item.code != nil && preferences.playsSound) }
    }

    private func showCode(_ item: ChatItem, source: PopupCard.Source) {
        guard let code = item.code else { return }
        popup.show(PopupCard.Content(kind: .code(code), source: source), preferences) { [weak self] in
            guard let self else { return }
            copyCode(item)
            popup.show(copiedCard(source), preferences, duration: 3)
        }
    }

    func copiedCard(_ source: PopupCard.Source) -> PopupCard.Content {
        PopupCard.Content(kind: .copied, source: preferences.clearsClipboard ? .init(text: L("Clears from the clipboard in 90 s")) : source)
    }

    /// Who a code is from and, when it is known, which line it came to. A name can be long, so it may take two rows.
    func source(_ sender: String, sim: Int?, line: Line?) -> PopupCard.Source {
        guard let name = line?.name ?? sim.map({ "SIM \($0)" }) else { return .init(text: sender) }
        return .init(text: L("\(sender), to \(name)"), rows: line == nil ? 1 : 2)
    }
}

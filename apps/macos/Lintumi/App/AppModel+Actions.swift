import AppKit
import LintumiKit

extension AppModel {
    var current: Conversation? { inbox.conversation(selection) }

    /// Runs something that the phone or the server may refuse, and says so.
    private func attempt(_ work: @escaping (any Messaging) async throws -> Void) {
        guard let messaging else { return }
        Task {
            do {
                try await work(messaging)
            } catch is URLError {
                notice = L("No connection to the server. Check your internet and try again.")
            } catch {
                log.error("action failed: \(String(describing: type(of: error)), privacy: .public)")
                notice = L("Something went wrong. Try again.")
            }
        }
    }

    // MARK: - Moving around

    func select(_ id: String) {
        isWritingNew = false
        selection = id
        copiedID = nil
        markSelectionRead()
    }

    /// Reading is what the user does in front of the window, not what happens behind it.
    func markSelectionRead() {
        guard isWindowKey, let current, current.unread > 0 else { return }
        markRead(current.id)
    }

    func markRead(_ id: String) { attempt { try await $0.markRead(conversation: id) } }

    func open(_ conversation: Conversation) {
        section = conversation.isArchived ? .archive : .messages
        filter = .all
        query = ""
        showMain()
        select(conversation.id)
    }

    func open(_ person: Person) {
        if let known = inbox.conversation(with: [person.address]) { open(known) } else { writeNew(to: [person]) }
    }

    func writeNew(to people: [Person] = []) {
        recipients = people
        isWritingNew = true
        showMain()
    }

    // MARK: - Texts

    func sim(for conversation: Conversation?) -> Int? {
        guard inbox.hasTwoSIMs else { return nil }
        return simChoices[conversation?.id ?? "new"] ?? conversation?.sim ?? 1
    }

    func swapSIM(for conversation: Conversation?) {
        simChoices[conversation?.id ?? "new"] = sim(for: conversation) == 1 ? 2 : 1
    }

    func reply(_ conversation: Conversation) {
        let body = (drafts[conversation.id] ?? "").trimmingCharacters(in: .whitespacesAndNewlines)
        guard !body.isEmpty else { return }
        drafts[conversation.id] = nil
        send(to: conversation.addresses, body: body, sim: sim(for: conversation), name: conversation.title) { [weak self] in
            self?.drafts[conversation.id] = body
        }
    }

    func sendNew() {
        let body = (drafts["new"] ?? "").trimmingCharacters(in: .whitespacesAndNewlines), addresses = recipients.map(\.address)
        guard !body.isEmpty, !addresses.isEmpty else { return }
        let name = recipients.map(\.name).joined(separator: ", ")
        drafts["new"] = nil
        send(to: addresses, body: body, sim: sim(for: nil), name: name, sent: { [weak self] in
            guard let self else { return }
            isWritingNew = false
            recipients = []
            section = .messages
            filter = .all
            // The next inbox has the conversation, if this one does not.
            selection = inbox.conversation(with: addresses)?.id ?? "new:" + addresses.sorted().joined(separator: ",")
        }, failed: { [weak self] in self?.drafts["new"] = body })
    }

    private func send(
        to addresses: [String], body: String, sim: Int?, name: String, sent: @escaping () -> Void = {}, failed: @escaping () -> Void
    ) {
        attempt { [weak self] messaging in
            do {
                let id = try await messaging.send(to: addresses, body: body, sim: sim)
                sent()
                self?.warnIfWaiting(id, name: name)
            } catch {
                failed()
                throw error
            }
        }
    }

    /// The server can wake a sleeping phone, so give it some time before saying that it is away.
    private func warnIfWaiting(_ command: String, name: String) {
        Task {
            try? await Task.sleep(for: .seconds(12))
            let item = inbox.conversations.flatMap(\.items).first { $0.commandID == command }
            guard item?.delivery == .waitingPhone, phone?.online == false else { return }
            popup.show(PopupCard.Content(kind: .waiting, source: L("Your phone is offline. The text to \(name) goes out when it is back.")), preferences)
        }
    }

    func retry(_ item: ChatItem) {
        guard let conversation = inbox.conversation(item.conversationID) else { return }
        attempt { messaging in
            _ = try await messaging.send(to: conversation.addresses, body: item.body, sim: item.sim)
            if let command = item.commandID { try await messaging.dismiss(command: command) }
        }
    }

    func cancel(_ item: ChatItem) {
        guard let command = item.commandID else { return }
        attempt { try await $0.cancel(command: command) }
    }

    func remove(_ item: ChatItem) {
        guard let command = item.commandID else { return }
        attempt { try await $0.dismiss(command: command) }
    }

    func setArchived(_ archived: Bool, _ conversation: Conversation) {
        if selection == conversation.id { selection = nil }
        attempt { try await $0.setArchived(archived, conversation: conversation.id) }
    }

    func confirm(_ confirmation: Confirmation) {
        switch confirmation {
        case let .deleteConversation(id): attempt { try await $0.delete(conversation: id) }
        case let .deleteMessage(id): attempt { try await $0.delete(message: id) }
        case .unlink: unlink()
        }
    }

    // MARK: - Codes

    func copyCode(_ item: ChatItem) {
        guard let code = item.code else { return }
        clipboard.copy(code, clearAfter: preferences.clearsClipboard ? .seconds(90) : nil)
        copiedID = item.id
        if preferences.marksRead, item.isUnread { markRead(item.conversationID) }
    }

    func copyText(_ text: String) {
        NSPasteboard.general.clearContents()
        NSPasteboard.general.setString(text, forType: .string)
    }

    // MARK: - Files

    func image(_ attachment: Attachment) async -> NSImage? {
        if let known = images.object(forKey: attachment.id as NSString) { return known }
        guard let data = try? await messaging?.attachment(attachment.id), let image = NSImage(data: data) else { return nil }
        images.setObject(image, forKey: attachment.id as NSString)
        return image
    }

    func save(_ attachment: Attachment) {
        attempt { messaging in
            let data = try await messaging.attachment(attachment.id)
            let panel = NSSavePanel()
            // The name comes from whoever sent it.
            panel.nameFieldStringValue = attachment.name.replacingOccurrences(of: "/", with: "-")
            guard panel.runModal() == .OK, let url = panel.url else { return }
            try data.write(to: url, options: .atomic)
        }
    }
}

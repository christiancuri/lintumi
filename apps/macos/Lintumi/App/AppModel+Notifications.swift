import AppKit
import LintumiKit

/// Ordinary texts, announced by the system. Codes and links have the card.
extension AppModel {
    private static let summaryID = "summary"
    private static let failurePrefix = "failed-"

    private var noticeSettings: NewTextRule.Settings {
        NewTextRule.Settings(
            notifies: preferences.notifiesTexts, showsText: preferences.showsNotificationText, playsSound: preferences.playsNotificationSound,
            showsCard: preferences.showsCodes
        )
    }

    private func isOpen(_ conversationID: String) -> Bool { isWindowKey && !isWritingNew && selection == conversationID }

    func place(_ item: ChatItem) -> NewTextRule.Place {
        NewTextRule.place(item, isOpen: isOpen(item.conversationID), settings: noticeSettings)
    }

    /// `isSilent`: the code already made its own sound.
    func notify(_ item: ChatItem, sender: String, isSilent: Bool) {
        var note = NewTextRule.note(
            item, from: .init(sender: sender, line: inbox.line(of: item), canReply: inbox.conversation(item.conversationID)?.canReply == true),
            words: .init(newText: L("New text"), photo: L("Photo"), attachment: L("Attachment")), settings: noticeSettings
        )
        if isSilent { note.playsSound = false }
        announced.insert(item.id)
        notifier.show(note)
    }

    /// One for all of them. More that come in later change its number.
    func notifyMissed(_ items: [ChatItem]) {
        let new = items.filter { !isOpen($0.conversationID) }.map(\.id)
        guard preferences.notifiesTexts, !new.isEmpty else { return }
        summary.formUnion(new)
        summary.subtract(NewTextRule.finished(summary, in: inbox))
        guard !summary.isEmpty else { return }
        notifier.show(TextNote(id: Self.summaryID, title: L("\(summary.count) new texts"), playsSound: preferences.playsNotificationSound))
    }

    // MARK: - Taking them away

    /// Read here or on the phone, or deleted: nothing to announce any more.
    func clearNotifications() {
        var gone = NewTextRule.finished(announced, in: inbox)
        announced.subtract(gone)
        if !summary.isEmpty, NewTextRule.finished(summary, in: inbox) == summary {
            summary = []
            gone.insert(Self.summaryID)
        }
        for (id, conversation) in failures where isOpen(conversation) || inbox.conversation(conversation) == nil {
            failures[id] = nil
            gone.insert(id)
        }
        if !gone.isEmpty { notifier.remove(gone) }
    }

    func forgetNotifications() {
        announced = []
        summary = []
        failures = [:]
        replies = []
        answers = []
        notifier.removeAll()
    }

    /// The ones from before the app was opened again.
    func findNotifications() {
        Task { [session] in
            let shown = await notifier.shown()
            guard self.session == session else { return }
            announced.formUnion(shown.filter { !$0.hasPrefix(Self.failurePrefix) })
            if hasInbox { clearNotifications() }
        }
    }

    // MARK: - Permission

    func askForNotifications() {
        guard phase == .linked, preferences.notifiesTexts else { return }
        Task { notificationAccess = await notifier.ask() }
    }

    func checkNotificationAccess() { Task { notificationAccess = await notifier.access() } }

    func openNotificationSettings() {
        let id = Bundle.main.bundleIdentifier ?? ""
        if let url = URL(string: "x-apple.systempreferences:com.apple.Notifications-Settings.extension?id=\(id)") { NSWorkspace.shared.open(url) }
    }

    // MARK: - Answers

    /// A click can open the app, before its texts are here.
    func answer(_ answer: NotificationAnswer) {
        guard phase != .unlinked else { return showMain() }
        guard hasInbox else { return answers.append(answer) }
        let conversation = inbox.conversation(answer.conversationID)
        switch answer.kind {
        case .open:
            if let conversation { open(conversation) } else { showMain() }
        case .read:
            if let conversation { markRead(conversation.id) }
        case let .reply(text):
            let body = text.trimmingCharacters(in: .whitespacesAndNewlines)
            if !body.isEmpty { reply(body, to: conversation, note: answer.noteID) }
        }
    }

    func answerWaiting() {
        let waiting = answers
        answers = []
        waiting.forEach(answer)
    }

    private func reply(_ body: String, to conversation: Conversation?, note: String) {
        guard let conversation else {
            // It was deleted in the meantime. The words are at least not lost.
            return notifier.show(TextNote(id: Self.failurePrefix + note, title: L("Not sent"), body: body))
        }
        let received = conversation.items.first { $0.id == note } ?? conversation.last
        markRead(conversation.id)
        send(to: conversation.addresses, body: body, sim: simToAnswer(received), name: conversation.title, sent: { [weak self] id in
            self?.replies.insert(id)
            self?.checkReplies()
        }, failed: { [weak self] in
            guard let self else { return }
            drafts[conversation.id] = [drafts[conversation.id], body].compactMap(\.self).filter { !$0.isEmpty }.joined(separator: "\n")
            notifyFailure(note, conversation, L("What you wrote is in the conversation."))
        })
    }

    /// Nobody may be looking at the window, so a reply that did not go out says so.
    func checkReplies() {
        guard !replies.isEmpty else { return }
        for item in inbox.conversations.flatMap(\.items) {
            guard let id = item.originID, replies.contains(id), let delivery = item.delivery else { continue }
            if delivery.needsAttention {
                replies.remove(id)
                if !isOpen(item.conversationID), let conversation = inbox.conversation(item.conversationID) {
                    notifyFailure(id, conversation, problem(item))
                }
            } else if delivery == .sent || delivery == .delivered {
                replies.remove(id)
            }
        }
    }

    private func notifyFailure(_ id: String, _ conversation: Conversation, _ reason: String) {
        let noteID = Self.failurePrefix + id
        failures[noteID] = conversation.id
        notifier.show(TextNote(
            id: noteID, conversationID: conversation.id, title: L("Not sent"),
            subtitle: preferences.showsNotificationText ? conversation.title : "", body: reason == L("Not sent") ? "" : reason,
            playsSound: preferences.playsNotificationSound
        ))
    }
}

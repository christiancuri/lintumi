import Foundation

/// A system notification, ready to show.
public struct TextNote: Equatable, Sendable {
    public var id: String
    /// Groups the notifications. Nil for the summary.
    public var conversationID: String?
    public var title: String
    public var subtitle = ""
    public var body = ""
    public var playsSound = false
    public var canReply = false

    public init(
        id: String, conversationID: String? = nil, title: String, subtitle: String = "", body: String = "", playsSound: Bool = false, canReply: Bool = false
    ) {
        self.id = id
        self.conversationID = conversationID
        self.title = title
        self.subtitle = subtitle
        self.body = body
        self.playsSound = playsSound
        self.canReply = canReply
    }
}

/// When a new text is announced, where, and with which words. The Windows app has the same rules.
public enum NewTextRule {
    public struct Settings: Equatable, Sendable {
        public var notifies: Bool
        public var showsText: Bool
        public var playsSound: Bool
        /// The card for codes and links.
        public var showsCard: Bool

        public init(notifies: Bool = true, showsText: Bool = true, playsSound: Bool = true, showsCard: Bool = true) {
            self.notifies = notifies
            self.showsText = showsText
            self.playsSound = playsSound
            self.showsCard = showsCard
        }
    }

    public enum Place: Equatable, Sendable { case card, notification, nowhere }

    /// In the language of the app.
    public struct Words: Sendable {
        let newText, photo, attachment: String

        public init(newText: String, photo: String, attachment: String) {
            self.newText = newText
            self.photo = photo
            self.attachment = attachment
        }
    }

    /// Who sent it, and the line it came to when it is worth saying.
    public struct Origin: Sendable {
        let sender: String
        let line: Line?
        let canReply: Bool

        public init(sender: String, line: Line?, canReply: Bool) {
            self.sender = sender
            self.line = line
            self.canReply = canReply
        }
    }

    /// `isOpen`: its conversation is in front of the user, in the focused window.
    public static func place(_ item: ChatItem, isOpen: Bool, settings: Settings) -> Place {
        guard item.isIncoming else { return .nowhere }
        if settings.showsCard, item.code != nil || LinkDetector.find(item.body) != nil { return .card }
        return settings.notifies && item.isUnread && !isOpen ? .notification : .nowhere
    }

    /// Without the text it says neither who nor where, and there is no answering somebody you do not see.
    public static func note(_ item: ChatItem, from origin: Origin, words: Words, settings: Settings) -> TextNote {
        guard settings.showsText else {
            return TextNote(id: item.id, conversationID: item.conversationID, title: words.newText, playsSound: settings.playsSound)
        }
        let file = item.attachments.first.map { $0.isImage ? words.photo : words.attachment }
        return TextNote(
            id: item.id, conversationID: item.conversationID, title: origin.sender, subtitle: origin.line?.name ?? "",
            body: item.body.isEmpty ? file ?? words.newText : item.body, playsSound: settings.playsSound, canReply: origin.canReply
        )
    }

    /// Whether a text that did not just come in belongs in the summary. `historyEnd` is when the first read of the account
    /// ended: the phone may still send its history after that.
    public static func isMissed(_ message: Message, isKnown: Bool, historyEnd: Int64?) -> Bool {
        guard let historyEnd, message.direction == .incoming, !message.read, !isKnown else { return false }
        return message.at > historyEnd
    }

    /// Of these texts, the ones to stop announcing: read here or on the phone, or deleted.
    public static func finished(_ ids: Set<String>, in inbox: Inbox) -> Set<String> {
        guard !ids.isEmpty else { return [] }
        return ids.subtracting(inbox.conversations.lazy.flatMap(\.items).filter(\.isUnread).map(\.id))
    }
}

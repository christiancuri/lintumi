import Foundation

public enum InboxFilter: String, CaseIterable, Sendable { case all, unread, people, codes }

public struct SearchHit: Identifiable, Equatable, Sendable {
    public var id: String { conversation.id }
    public let conversation: Conversation
    /// The newest text that matches, when it was not the name or the number.
    public let item: ChatItem?
}

extension Inbox {
    public func hits(filter: InboxFilter, archived: Bool = false, query: String = "") -> [SearchHit] {
        let query = query.trimmingCharacters(in: .whitespacesAndNewlines)
        // Searching looks everywhere, the archive too.
        let pool = conversations.filter { !query.isEmpty || $0.isArchived == archived }.filter { $0.passes(filter) }
        guard !query.isEmpty else { return pool.map { SearchHit(conversation: $0, item: nil) } }
        let digits = Addresses.digits(query)
        let isNumber = digits.count >= 3 && !query.contains(where: \.isLetter)
        return pool.compactMap { conversation in
            if conversation.title.matches(query)
                || (isNumber && conversation.addresses.contains { Addresses.digits($0).contains(digits) }) {
                return SearchHit(conversation: conversation, item: nil)
            }
            return conversation.items.last { $0.body.matches(query) }.map { SearchHit(conversation: conversation, item: $0) }
        }
    }

    public func people(matching query: String) -> [Person] {
        let query = query.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !query.isEmpty else { return people }
        let digits = Addresses.digits(query)
        return people.filter { $0.name.matches(query) || (digits.count >= 3 && Addresses.digits($0.address).contains(digits)) }
    }
}

extension Conversation {
    func passes(_ filter: InboxFilter) -> Bool {
        switch filter {
        case .all: true
        case .unread: unread > 0
        case .people: isPerson && lastCode == nil
        case .codes: lastCode != nil
        }
    }
}

extension String {
    /// Ignores case and accents, so "tomas" finds "Tomás".
    func matches(_ query: String) -> Bool { range(of: query, options: [.caseInsensitive, .diacriticInsensitive]) != nil }
}

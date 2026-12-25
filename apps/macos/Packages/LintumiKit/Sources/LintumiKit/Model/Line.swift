import Foundation

/// A line of the phone, with the name that every client gives it.
public struct Line: Identifiable, Equatable, Sendable {
    public var id: String
    /// Nil when its SIM is not in the phone.
    public var slot: Int?
    public var name: String
    public var number: String?
    public var color: SIMColor

    /// The lines in the phone first, by slot. Two of them never have the same name.
    public static func named(_ sims: [String: SIMPayload]) -> [Line] {
        let names = sims.mapValues(name)
        let inPhone = Dictionary(grouping: sims.filter { $0.value.slot != nil }.keys) { names[$0] ?? "" }
        return sims.map { id, sim in
            var name = names[id] ?? ""
            if let slot = sim.slot, inPhone[name]?.count ?? 0 > 1 { name += " · SIM \(slot)" }
            return Line(id: id, slot: sim.slot, name: name, number: filled(sim.number), color: sim.color)
        }.sorted { ($0.slot ?? .max, $0.name, $0.id) < ($1.slot ?? .max, $1.name, $1.id) }
    }

    private static func name(_ sim: SIMPayload) -> String {
        let name = filled(sim.label) ?? filled(sim.carrier) ?? sim.slot.map { "SIM \($0)" } ?? "SIM"
        let digits = Addresses.digits(sim.number ?? "")
        return digits.isEmpty ? name : "\(name) · \(digits.suffix(4))"
    }

    private static func filled(_ text: String?) -> String? {
        text.map { $0.trimmingCharacters(in: .whitespacesAndNewlines) }.flatMap { $0.isEmpty ? nil : $0 }
    }
}

/// The SIM a text goes out with: the line and, for a phone that does not know lines, its slot.
public struct SIMChoice: Equatable, Sendable {
    public var id: String?
    public var slot: Int?

    public init(id: String? = nil, slot: Int?) {
        self.id = id
        self.slot = slot
    }

    public init(_ line: Line) { self.init(id: line.id, slot: line.slot) }
}

extension Inbox {
    public var linesInPhone: [Line] { lines.filter { $0.slot != nil } }

    /// The line to show for a text. Nil while there is only one, or when the text does not say it.
    public func line(of item: ChatItem) -> Line? {
        guard lines.count > 1 else { return nil }
        if let known = lines.first(where: { $0.id == item.simID }) { return known }
        // An older client asked for a slot, and the text goes out with what is in it now.
        guard item.simID == nil, let slot = item.sim, [.waitingServer, .waitingPhone, .sending].contains(item.delivery) else { return nil }
        return lines.first { $0.slot == slot }
    }

    /// The line of a conversation's newest text.
    public func line(of conversation: Conversation) -> Line? { conversation.last.flatMap(line) }

    /// Where a conversation that used more than one line changes to another, by text. Empty when it always used the same.
    public func lineChanges(in conversation: Conversation) -> [String: Line] {
        var changes: [String: Line] = [:]
        var current: String?
        for item in conversation.items {
            guard let line = line(of: item), line.id != current else { continue }
            changes[item.id] = line
            current = line.id
        }
        return changes.count > 1 ? changes : [:]
    }

    /// The line to answer this text with: its own if it is still in the phone, else the first one.
    public func lineToAnswer(_ item: ChatItem?) -> Line? {
        let inPhone = linesInPhone
        let own = item.flatMap { item in inPhone.first { item.simID == nil ? $0.slot == item.sim : $0.id == item.simID } }
        return own ?? inPhone.first
    }

    /// Another line in the phone, for a text that its own could not send.
    public func otherLine(than item: ChatItem) -> Line? { item.simID.flatMap { own in linesInPhone.first { $0.id != own } } }
}

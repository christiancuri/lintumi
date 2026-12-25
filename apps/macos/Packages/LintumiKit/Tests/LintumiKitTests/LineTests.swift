import Foundation
@testable import LintumiKit
import Testing

private func item(
    _ id: String, _ sim: Int? = nil, _ simID: String? = nil, at: Int64 = 1, delivery: Delivery? = nil, body: String = "Hi", unread: Bool = true,
    files: [LintumiKit.Attachment] = []
) -> ChatItem {
    ChatItem(
        id: id, conversationID: "c", date: Date(milliseconds: at), delivery: delivery, body: body, from: nil, sim: sim, simID: simID,
        attachments: files, code: CodeDetector.find(body), isUnread: unread, commandID: nil, isDeleting: false
    )
}

private func inbox(_ items: [ChatItem], _ sims: [String: SIMPayload]) -> Inbox {
    var inbox = Inbox()
    inbox.lines = Line.named(sims)
    inbox.conversations = [Conversation(id: "c", addresses: ["40404"], names: [nil], items: items, unread: 0, isArchived: false, isDeleting: false)]
    return inbox
}

private let two = ["a": SIMPayload(slot: 1, carrier: "Claro", number: "+5511555551234"), "b": SIMPayload(slot: 2, label: "Work", carrier: "Vivo")]

@Suite struct LineTests {
    @Test(arguments: [
        (SIMPayload(slot: 1, label: "Work", carrier: "Claro", number: "+15550100009"), "Work · 0009"),
        (SIMPayload(slot: 1, carrier: "Claro", number: "+55 11 5555-1234"), "Claro · 1234"),
        (SIMPayload(slot: 2, carrier: "Claro"), "Claro"),
        (SIMPayload(slot: 2, label: " ", number: ""), "SIM 2"),
        (SIMPayload(slot: 2, number: "+15550100009"), "SIM 2 · 0009"),
        (SIMPayload(slot: nil), "SIM"),
        (SIMPayload(slot: nil, label: "Old", number: "+15550100009"), "Old · 0009"),
    ]) func names(sim: SIMPayload, name: String) {
        #expect(Line.named(["a": sim]).map(\.name) == [name])
    }

    @Test func equalNamesSayTheirSlot() {
        let old = SIMPayload(slot: nil, carrier: "eSIM")
        let lines = Line.named(["b": SIMPayload(slot: 2, carrier: "eSIM"), "a": SIMPayload(slot: 1, carrier: "eSIM"), "z": old])
        #expect(lines.map(\.name) == ["eSIM · SIM 1", "eSIM · SIM 2", "eSIM"])
        #expect(Line.named(["a": SIMPayload(slot: 1, carrier: "eSIM"), "z": old]).map(\.name) == ["eSIM", "eSIM"])
    }

    @Test func aTextShowsItsLine() {
        let box = inbox([], two)
        #expect(box.line(of: item("m", 2, "a"))?.id == "a")
        #expect(box.line(of: item("m", 2)) == nil, "it may have been another SIM")
        #expect(box.line(of: item("m", 2, delivery: .waitingPhone))?.id == "b")
        #expect(box.line(of: item("m", 2, "gone", delivery: .waitingPhone)) == nil)
        #expect(inbox([], ["a": SIMPayload(slot: 1)]).line(of: item("m", 1, "a")) == nil, "one line needs no name")
    }

    @Test func aConversationMarksOnlyChanges() {
        let mixed = inbox([item("1", 1, "a"), item("2", 1, "a"), item("3", 1), item("4", 2, "b"), item("5", 1, "a")], two)
        #expect(mixed.lineChanges(in: mixed.conversations[0]).mapValues(\.id) == ["1": "a", "4": "b", "5": "a"])
        let same = inbox([item("1", 1, "a"), item("2", 1, "a")], two)
        #expect(same.lineChanges(in: same.conversations[0]).isEmpty)
        #expect(same.line(of: same.conversations[0])?.id == "a")
    }

    @Test func answersUseTheLineOfTheText() {
        let box = inbox([], two)
        #expect(box.lineToAnswer(item("m", 1, "b"))?.id == "b")
        #expect(box.lineToAnswer(item("m", 2))?.id == "b")
        #expect(box.lineToAnswer(nil)?.id == "a")
        var moved = two
        moved["b"]?.slot = nil
        #expect(inbox([], moved).lineToAnswer(item("m", 2, "b"))?.id == "a")
        #expect(inbox([], [:]).lineToAnswer(item("m", 2)) == nil)
        #expect(box.otherLine(than: item("m", 1, "a"))?.id == "b" && box.otherLine(than: item("m", 1)) == nil)
        #expect(inbox([], moved).otherLine(than: item("m", 1, "a")) == nil)
    }
}

@Suite struct NewTextTests {
    private let words = NewTextRule.Words(newText: "New text", photo: "Photo", attachment: "Attachment")
    private let code = "Your code: 123-456"

    @Test func oneTextIsAnnouncedOnce() {
        func place(_ item: ChatItem, open: Bool = false, _ settings: NewTextRule.Settings = .init()) -> NewTextRule.Place {
            NewTextRule.place(item, isOpen: open, settings: settings)
        }
        #expect(place(item("m")) == .notification)
        #expect(place(item("m"), open: true) == .nowhere)
        #expect(place(item("m", unread: false)) == .nowhere)
        #expect(place(item("m", delivery: .sent)) == .nowhere)
        #expect(place(item("m"), .init(notifies: false)) == .nowhere)
        #expect(place(item("m", body: code)) == .card)
        #expect(place(item("m", body: code), open: true, .init(notifies: false)) == .card)
        #expect(place(item("m", body: code), .init(showsCard: false)) == .notification)
    }

    @Test func whatItSays() {
        func note(_ item: ChatItem, _ settings: NewTextRule.Settings = .init()) -> TextNote {
            NewTextRule.note(item, from: .init(sender: "Marina", line: Line.named(two)[0], canReply: true), words: words, settings: settings)
        }
        #expect(note(item("m")) == TextNote(
            id: "m", conversationID: "c", title: "Marina", subtitle: "Claro · 1234", body: "Hi", playsSound: true, canReply: true
        ))
        let photo = LintumiKit.Attachment(id: "p", mime: "image/jpeg", name: "", size: 1)
        let file = LintumiKit.Attachment(id: "f", mime: "text/vcard", name: "", size: 1)
        #expect(note(item("m", body: "", files: [photo])).body == "Photo")
        #expect(note(item("m", body: "", files: [file])).body == "Attachment")
        #expect(note(item("m", body: "Look", files: [photo])).body == "Look")
        let hidden = note(item("m"), .init(showsText: false, playsSound: false))
        #expect(hidden == TextNote(id: "m", conversationID: "c", title: "New text"))
    }

    @Test func onlyNewsIsInTheSummary() {
        func missed(_ at: Int64, read: Bool = false, _ direction: Direction = .incoming, known: Bool = false, end: Int64? = 100) -> Bool {
            let message = Message(id: "m", conversationId: "c", direction: direction, at: at, read: read, status: .received, payload: "", seq: 1)
            return NewTextRule.isMissed(message, isKnown: known, historyEnd: end)
        }
        #expect(missed(101))
        #expect(!missed(100) && !missed(101, read: true) && !missed(101, .outgoing) && !missed(101, known: true) && !missed(101, end: nil))
    }

    @Test func readAndDeletedTextsAreFinished() {
        let box = inbox([item("new"), item("read", unread: false)], [:])
        #expect(NewTextRule.finished(["new", "read", "deleted"], in: box) == ["read", "deleted"])
    }
}

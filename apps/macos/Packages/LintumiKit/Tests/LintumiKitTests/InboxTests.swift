import Foundation
@testable import LintumiKit
import Testing

private let marina = "+551155500118"
private let now = Date(milliseconds: 1_800_000_000_000)

private func message(
    _ id: String, in conversation: String = "c1", _ direction: Direction = .incoming, at: Int64, read: Bool = true, status: MessageStatus = .received,
    body: String = "Hi", addresses: [String] = [marina], sim: Int? = 1, command: String? = nil
) -> PlainMessage {
    PlainMessage(
        message: Message(id: id, conversationId: conversation, direction: direction, at: at, read: read, status: status, payload: "", seq: at),
        payload: MessagePayload(addresses: addresses, from: nil, body: body, sim: sim, commandId: command)
    )
}

private func command(
    _ id: String, _ state: CommandState, to addresses: [String] = [marina], at: Int64 = Date().milliseconds, error: String? = nil,
    message: String? = nil, local: Bool = false
) -> PlainCommand {
    PlainCommand(
        command: Command(
            id: id, type: .send, payload: "", state: state, errorCode: error, messageId: message, createdAt: at, expiresAt: 0, deviceId: "d", seq: 1
        ),
        content: .send(SendPayload(addresses: addresses, body: "On my way", sim: nil)), isLocal: local
    )
}

private let people = [Person(name: "Marina Sales", address: marina), Person(name: "Tomás Rey", address: "+552155500177")]

@Suite struct InboxTests {
    @Test func groupsSortsAndCounts() {
        let inbox = Inbox.build(messages: [
            message("a", at: 10, read: false), message("b", at: 5), message("x", in: "c2", at: 20, read: false, addresses: ["40404"], sim: 2),
        ], people: people, commands: [], readUpTo: ["c2": 20])
        #expect(inbox.conversations.map(\.id) == ["c2", "c1"])
        #expect(inbox.conversations[1].items.map(\.id) == ["b", "a"])
        #expect(inbox.conversations[1].title == "Marina Sales")
        #expect(inbox.unread == 1)
        #expect(inbox.hasTwoSIMs)
    }

    @Test func aTextIsNeverSentBeforeThePhoneSaysSo() {
        func delivery(_ command: PlainCommand) -> Delivery? {
            Inbox.build(messages: [message("a", at: 1)], people: people, commands: [command]).conversations[0].last?.delivery
        }
        #expect(delivery(command("k", .queued, local: true)) == .waitingServer)
        #expect(delivery(command("k", .queued)) == .waitingPhone)
        #expect(delivery(command("k", .accepted)) == .sending)
        #expect(delivery(command("k", .sent)) == .sent)
        #expect(delivery(command("k", .delivered)) == .delivered)
        #expect(delivery(command("k", .failed, error: "no_service")) == .failed(code: "no_service"))
        #expect(delivery(command("k", .expired)) == .expired)
        #expect(delivery(command("k", .uncertain)) == .uncertain)
        #expect(delivery(command("k", .failed, error: "cancelled")) == nil)
    }

    @Test func theMessageTakesThePlaceOfItsCommand() {
        let byCommand = Inbox.build(
            messages: [message("m", .outgoing, at: 60, status: .sent, body: "On my way", command: "k")], people: people, commands: [command("k", .sent)]
        )
        #expect(byCommand.conversations.flatMap(\.items).map(\.id) == ["m"])
        let byMessage = Inbox.build(messages: [message("m", .outgoing, at: 60, status: .sent)], people: people, commands: [command("k", .sent, message: "m")])
        #expect(byMessage.conversations.flatMap(\.items).map(\.id) == ["m"])
        let deleted = Inbox.build(messages: [], people: people, commands: [command("k", .sent, message: "m")], deletedIDs: ["m"])
        #expect(deleted.conversations.isEmpty)
    }

    @Test(arguments: [MessageStatus.pending, .sent]) func aFailureWinsOverAnOlderRecord(status: MessageStatus) {
        let failed = Inbox.build(
            messages: [message("m", .outgoing, at: 60, status: status, command: "k")], people: people, commands: [command("k", .failed)]
        )
        #expect(failed.conversations.flatMap(\.items).map(\.delivery) == [.failed(code: nil)])
        let byMessage = Inbox.build(
            messages: [message("m", .outgoing, at: 60, status: status)], people: people, commands: [command("k", .failed, message: "m")]
        )
        #expect(byMessage.conversations.flatMap(\.items).map(\.delivery) == [.failed(code: nil)])
    }

    @Test func aCommandTheServerRemovedIsNotWaitedFor() {
        let week: Int64 = 7 * 24 * 3600 * 1000
        func delivery(_ state: CommandState, age: Int64, local: Bool = false, messages: [PlainMessage] = []) -> Delivery? {
            let old = command("k", state, at: now.milliseconds - age, local: local)
            return Inbox.build(messages: messages, people: people, commands: [old], now: now).conversations[0].last?.delivery
        }
        #expect(delivery(.queued, age: week) == .waitingPhone)
        #expect(delivery(.accepted, age: week) == .sending)
        #expect(delivery(.queued, age: week + 1, local: true) == .expired)
        #expect(delivery(.queued, age: week + 1) == .expired)
        #expect(delivery(.accepted, age: week + 1) == .uncertain)
        #expect(delivery(.failed, age: week + 1) == .failed(code: nil))

        let pending = [message("m", .outgoing, at: 60, status: .pending, command: "k")]
        #expect(delivery(.accepted, age: week, messages: pending) == .sending)
        #expect(delivery(.queued, age: week + 1, messages: pending) == .uncertain)
        #expect(delivery(.accepted, age: week + 1, messages: pending) == .uncertain)

        var delete = command("d", .queued, at: now.milliseconds - week - 1)
        delete.content = .delete(DeletePayload(messageIds: ["a"]))
        let kept = Inbox.build(messages: [message("a", at: 10)], people: people, commands: [delete], now: now)
        #expect(kept.conversations[0].items.map(\.isDeleting) == [false])
    }

    @Test func nullSenderAndSIM() throws {
        let json = #"{"addresses":["BANCO"],"from":null,"body":"Your code: 123-456","sim":null}"#
        var plain = message("a", at: 1)
        plain.payload = try JSONDecoder().decode(MessagePayload.self, from: Data(json.utf8))
        let inbox = Inbox.build(messages: [plain], people: [], commands: [])
        #expect(inbox.conversations[0].title == "BANCO" && !inbox.conversations[0].canReply && !inbox.hasTwoSIMs)
        #expect(inbox.conversations[0].last?.code == "123456" && inbox.conversations[0].sim == nil)
    }

    @Test func aTypedNumberFindsItsConversation() {
        let messages = [message("a", at: 1)]
        #expect(Inbox.build(messages: messages, people: people, commands: [command("k", .queued, to: ["11 5550-0118"])]).conversations.count == 1)
        #expect(Inbox.build(messages: messages, people: people, commands: [command("k", .queued, to: ["+552155500118"])]).conversations.count == 2)
        // The same local number in two cities: no guessing.
        let two = messages + [message("b", in: "c2", at: 2, addresses: ["+552155500118"])]
        #expect(Inbox.build(messages: two, people: people, commands: [command("k", .queued, to: ["5550-0118"])]).conversations.count == 3)
    }

    @Test func aNewTextLeavesTheArchive() {
        let old = [message("a", at: 10)]
        #expect(Inbox.build(messages: old, people: people, commands: [], archivedAt: ["c1": 10]).conversations[0].isArchived)
        #expect(!Inbox.build(messages: old + [message("b", at: 11)], people: people, commands: [], archivedAt: ["c1": 10]).conversations[0].isArchived)
    }

    @Test func deletingShowsUntilThePhoneDidIt() {
        func inbox(_ state: CommandState) -> Inbox {
            var delete = command("k", state)
            delete.content = .delete(DeletePayload(messageIds: ["a"]))
            return Inbox.build(messages: [message("a", at: 10), message("b", at: 11)], people: people, commands: [delete])
        }
        #expect(inbox(.queued).conversations[0].items.map(\.isDeleting) == [true, false])
        #expect(inbox(.failed).conversations[0].items.map(\.isDeleting) == [false, false])
    }

    @Test func searchIgnoresAccentsAndFindsNumbers() {
        let inbox = Inbox.build(messages: [
            message("a", at: 10, body: "Traga o azeite"), message("b", at: 11, body: "ok"),
            message("c", in: "c2", at: 5, body: "Your code: 123-456", addresses: ["+552155500177"]),
        ], people: people, commands: [])
        #expect(inbox.hits(filter: .all, query: "tomas").map(\.id) == ["c2"])
        #expect(inbox.hits(filter: .all, query: "AZEITE").first?.item?.id == "a")
        #expect(inbox.hits(filter: .all, query: "5550-0118").map(\.id) == ["c1"])
        #expect(inbox.hits(filter: .codes).map(\.id) == ["c2"])
        #expect(inbox.hits(filter: .people).map(\.id) == ["c1"])
        #expect(inbox.hits(filter: .all, query: "nothing").isEmpty)
    }

    @Test func addresses() {
        #expect(Addresses.format(marina) == "+55 11 5550-0118")
        #expect(Addresses.format("+5511900000000") == "+55 11 90000-0000")
        #expect(Addresses.format("+15550100001") == "+1 555 010-0001")
        #expect(Addresses.format("40404") == "40404")
        #expect(Addresses.canReply("40404") && !Addresses.canReply("BANCO") && !Addresses.isPhone("40404"))
        #expect(Addresses.initials("Marina Sales") == "MS" && Addresses.initials("Dad") == "DA" && Addresses.initials("+55 11") == nil)
    }
}

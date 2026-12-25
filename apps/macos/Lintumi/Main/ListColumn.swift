import LintumiKit
import SwiftUI

struct ListColumn: View {
    @Bindable var model: AppModel
    @FocusState private var isSearching: Bool

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: 8) {
                Text(model.section.title).font(.system(size: 20, weight: .bold))
                Spacer()
                Button { model.writeNew() } label: { Label(L("New text"), systemImage: "pencil") }.buttonStyle(FilledButton()).fixedSize()
            }
            .padding(EdgeInsets(top: 18, leading: 20, bottom: 0, trailing: 20))
            search.padding(EdgeInsets(top: 16, leading: 20, bottom: 8, trailing: 20))
            if model.section == .messages { filters }
            if model.isKeyRefused { KeyRefusedBanner(model: model) }
            content
        }
        .frame(maxHeight: .infinity, alignment: .top)
        .background(Palette.surface)
        .onChange(of: model.searchFocus) { isSearching = true }
    }

    private var search: some View {
        HStack(spacing: 10) {
            Image(systemName: "magnifyingglass").font(.system(size: 14))
            TextField("", text: $model.query, prompt: Text(L("Search people and texts")).foregroundStyle(Palette.muted))
                .textFieldStyle(.plain).foregroundStyle(Palette.ink).focused($isSearching)
                .onExitCommand { model.query = ""; isSearching = false }
                .accessibilityLabel(L("Search people and texts"))
            if model.query.isEmpty {
                Text("⌘K").font(.system(size: 12, design: .monospaced)).accessibilityHidden(true)
            } else {
                Button { model.query = "" } label: { Image(systemName: "xmark.circle.fill").frame(width: 24, height: 24).contentShape(Rectangle()) }
                    .buttonStyle(.plain).accessibilityLabel(L("Clear search"))
            }
        }
        .foregroundStyle(Palette.muted)
        .padding(.horizontal, 14)
        .frame(height: 36)
        .background(Palette.mist, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
    }

    private var filters: some View {
        HStack(spacing: 2) {
            ForEach(InboxFilter.allCases, id: \.self) { filter in
                let isOn = model.filter == filter
                Button { model.filter = filter } label: {
                    Text(filter.title).font(.system(size: 13, weight: .medium)).lineLimit(1)
                        .padding(.horizontal, 13).frame(height: 34)
                        .foregroundStyle(isOn ? Palette.onInk : Palette.muted)
                        .background(isOn ? Palette.ink : .clear, in: Capsule()).contentShape(Capsule())
                }
                .buttonStyle(.plain).accessibilityAddTraits(isOn ? .isSelected : [])
            }
        }
        .padding(EdgeInsets(top: 0, leading: 16, bottom: 8, trailing: 16))
    }

    @ViewBuilder private var content: some View {
        switch model.section {
        case .messages: conversations(model.inbox.hits(filter: model.filter, query: model.query))
        case .archive: conversations(model.inbox.hits(filter: .all, archived: true, query: model.query))
        case .codes: codes
        case .contacts: contacts
        }
    }

    private func conversations(_ hits: [SearchHit]) -> some View {
        rows(isEmpty: hits.isEmpty) {
            ForEach(hits) { hit in
                Button { model.select(hit.id) } label: {
                    ConversationRow(hit: hit, line: line(hit), isSelected: model.selection == hit.id && !model.isWritingNew)
                }
                .buttonStyle(.plain)
                .contextMenu { ConversationMenu(model: model, conversation: hit.conversation) }
            }
        }
    }

    private func line(_ hit: SearchHit) -> Line? { (hit.item ?? hit.conversation.last).flatMap(model.inbox.line) }

    private var codes: some View {
        let items = model.inbox.codes(since: Date().addingTimeInterval(-30 * 86_400)).filter { item in
            let query = model.query.trimmingCharacters(in: .whitespaces)
            return query.isEmpty || title(item).localizedStandardContains(query) || item.body.localizedStandardContains(query)
        }
        return rows(isEmpty: items.isEmpty, spacing: 8) {
            ForEach(items) { item in
                CodeRow(item: item, sender: title(item), model: model)
                    .onTapGesture { model.select(item.conversationID) }
                    .padding(.horizontal, 10)
            }
        }
    }

    private func title(_ item: ChatItem) -> String { model.inbox.conversation(item.conversationID)?.title ?? "" }

    private var contacts: some View {
        let people = model.inbox.people(matching: model.query)
        return rows(isEmpty: people.isEmpty) {
            ForEach(people) { person in
                Button { model.open(person) } label: { PersonRow(person: person) }.buttonStyle(.plain)
            }
        }
    }

    private func rows(isEmpty: Bool, spacing: CGFloat = 2, @ViewBuilder _ content: () -> some View) -> some View {
        ScrollView {
            LazyVStack(spacing: spacing) {
                if isEmpty {
                    Text(model.query.isEmpty ? L("Nothing here") : L("No texts match."))
                        .foregroundStyle(Palette.muted).padding(EdgeInsets(top: 24, leading: 12, bottom: 24, trailing: 12))
                        .frame(maxWidth: .infinity, alignment: .leading)
                }
                content()
            }
            .padding(EdgeInsets(top: model.section == .messages ? 0 : 8, leading: 10, bottom: 12, trailing: 10))
        }
    }
}

/// Stays until the Mac is linked again: new texts may not open, and there is nothing else to do about it.
private struct KeyRefusedBanner: View {
    let model: AppModel

    var body: some View {
        HStack(alignment: .firstTextBaseline, spacing: 12) {
            Image(systemName: "lock").font(.system(size: 14))
            VStack(alignment: .leading, spacing: 6) {
                Text(L("This Mac got a new key that may not be from your phone, and did not use it. Unlink this Mac and link it again."))
                    .fixedSize(horizontal: false, vertical: true)
                Button { model.showSettings(.phone) } label: { Text(L("Open settings")).fontWeight(.semibold).underline() }.buttonStyle(.plain)
            }
        }
        .font(.small)
        .foregroundStyle(Palette.danger)
        .padding(EdgeInsets(top: 12, leading: 14, bottom: 12, trailing: 14))
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(Palette.mist, in: RoundedRectangle(cornerRadius: 14, style: .continuous))
        .padding(EdgeInsets(top: 4, leading: 20, bottom: 12, trailing: 20))
        .accessibilityElement(children: .contain)
    }
}

struct PersonRow: View {
    let person: Person

    var body: some View {
        HStack(spacing: 12) {
            Avatar(name: person.name)
            VStack(alignment: .leading, spacing: 1) {
                Text(person.name).font(.system(size: 15, weight: .medium))
                Text(Addresses.format(person.address)).font(.small).foregroundStyle(Palette.muted)
            }
            .lineLimit(1)
            Spacer(minLength: 0)
        }
        .padding(10)
        .contentShape(Rectangle())
    }
}

extension InboxFilter {
    @MainActor var title: String {
        switch self {
        case .all: L("All")
        case .unread: L("Unread")
        case .people: L("People")
        case .codes: L("Codes")
        }
    }
}

struct ConversationRow: View {
    let hit: SearchHit
    let line: Line?
    let isSelected: Bool

    private var conversation: Conversation { hit.conversation }

    var body: some View {
        HStack(spacing: 12) {
            Avatar(conversation)
            VStack(alignment: .leading, spacing: 1) {
                HStack(alignment: .firstTextBaseline, spacing: 8) {
                    Text(conversation.title).font(.system(size: 15, weight: conversation.unread > 0 ? .semibold : .medium))
                    Spacer(minLength: 0)
                    if let line { LineGlyph(line: line) }
                    if let date = (hit.item ?? conversation.last)?.date {
                        Text(Times.short(date)).font(.tiny).foregroundStyle(conversation.unread > 0 ? Palette.teal : Palette.muted)
                    }
                }
                HStack(spacing: 8) {
                    if let problem { Image(systemName: problem).font(.system(size: 11)).foregroundStyle(Palette.muted) }
                    Text(preview).font(.small).foregroundStyle(Palette.muted)
                    Spacer(minLength: 0)
                    if let code = conversation.lastCode, hit.item == nil {
                        Text(CodeDetector.display(code)).font(.code(12)).foregroundStyle(Palette.codeInk)
                            .padding(.horizontal, 8).padding(.vertical, 2)
                            .background(Palette.codeSoft, in: RoundedRectangle(cornerRadius: 8)).fixedSize()
                    }
                }
            }
            .lineLimit(1)
        }
        .padding(10)
        .background(isSelected ? Palette.tealSoft : .clear, in: RoundedRectangle(cornerRadius: 14, style: .continuous))
        .contentShape(Rectangle())
        .opacity(conversation.isDeleting ? 0.45 : 1)
        .accessibilityElement(children: .combine)
        .accessibilityValue(conversation.unread > 0 ? L("Unread") : "")
    }

    private var problem: String? {
        guard hit.item == nil, let delivery = conversation.last?.delivery else { return nil }
        if delivery.needsAttention { return "exclamationmark.circle" }
        return delivery == .sent || delivery == .delivered ? nil : "clock"
    }

    private var preview: String {
        guard let item = hit.item ?? conversation.last else { return "" }
        let text = item.body.isEmpty ? item.attachments.first.map(Self.name) ?? "" : item.body.replacingOccurrences(of: "\n", with: " ")
        return item.isIncoming ? text : L("You: \(text)")
    }

    private static func name(_ attachment: Attachment) -> String {
        switch attachment.mime.split(separator: "/").first {
        case "image": L("Photo")
        case "video": L("Video")
        case "audio": L("Audio")
        default: L("File")
        }
    }
}

struct ConversationMenu: View {
    let model: AppModel
    let conversation: Conversation

    var body: some View {
        if conversation.unread > 0 { Button(L("Mark as read")) { model.markRead(conversation.id) } }
        Button(conversation.isArchived ? L("Move to messages") : L("Archive conversation")) { model.setArchived(!conversation.isArchived, conversation) }
        if !conversation.isGroup, let address = conversation.addresses.first {
            Button(L("Copy number")) { model.copyText(address) }
        }
        Divider()
        Button(L("Delete conversation…"), role: .destructive) { model.confirmation = .deleteConversation(conversation.id) }
            .disabled(conversation.isDeleting)
    }
}

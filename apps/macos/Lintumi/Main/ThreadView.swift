import LintumiKit
import SwiftUI

struct ThreadView: View {
    let model: AppModel
    let conversation: Conversation

    var body: some View {
        VStack(spacing: 0) {
            header
            Divider().overlay(Palette.line)
            messages
            if conversation.canReply {
                Composer(
                    text: Binding(get: { model.drafts[conversation.id] ?? "" }, set: { model.drafts[conversation.id] = $0 }),
                    prompt: conversation.isGroup ? L("Text the group") : L("Text \(conversation.title)"),
                    model: model, conversation: conversation, send: { model.reply(conversation) }
                )
            } else {
                Text(L("This sender does not take replies."))
                    .foregroundStyle(Palette.muted).frame(maxWidth: .infinity, alignment: .leading)
                    .padding(EdgeInsets(top: 15, leading: 18, bottom: 15, trailing: 18))
                    .overlay(RoundedRectangle(cornerRadius: 18, style: .continuous).strokeBorder(Palette.line))
                    .padding(EdgeInsets(top: 0, leading: 24, bottom: 24, trailing: 24))
            }
        }
    }

    private var header: some View {
        HStack(spacing: 12) {
            Avatar(conversation)
            VStack(alignment: .leading, spacing: 0) {
                Text(conversation.title).font(.system(size: 17, weight: .semibold)).lineLimit(1)
                HStack(spacing: 8) {
                    if !subtitle.isEmpty { Text(subtitle).lineLimit(1) }
                    if let line = model.inbox.line(of: conversation) { LineLabel(line: line) }
                }
                .font(.small).foregroundStyle(Palette.muted)
            }
            Spacer(minLength: 8)
            Button { model.setArchived(!conversation.isArchived, conversation) } label: {
                Image(systemName: conversation.isArchived ? "tray.and.arrow.up" : "archivebox").font(.system(size: 17))
                    .frame(width: 44, height: 44).contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .help(conversation.isArchived ? L("Move to messages") : L("Archive conversation"))
            .accessibilityLabel(conversation.isArchived ? L("Move to messages") : L("Archive conversation"))
            Menu { ConversationMenu(model: model, conversation: conversation) } label: {
                Image(systemName: "ellipsis").rotationEffect(.degrees(90)).font(.system(size: 17))
                    .frame(width: 44, height: 44).contentShape(Rectangle())
            }
            .menuStyle(.button).buttonStyle(.plain).menuIndicator(.hidden)
            .accessibilityLabel(L("More"))
        }
        .padding(EdgeInsets(top: 14, leading: 24, bottom: 14, trailing: 24))
    }

    private var subtitle: String {
        if conversation.isDeleting { return L("Waiting for the phone to delete it") }
        if conversation.isGroup { return L("\(conversation.addresses.count) people") }
        guard let address = conversation.addresses.first else { return "" }
        if Addresses.isShortCode(address) { return L("Short code \(address)") }
        if !conversation.canReply { return conversation.isKnown ? address : "" }
        return conversation.isKnown ? Addresses.format(address) : L("Not in your contacts")
    }

    private var messages: some View {
        let changes = model.inbox.lineChanges(in: conversation)
        return ScrollView {
            LazyVStack(spacing: 6) {
                ForEach(Array(conversation.items.enumerated()), id: \.element.id) { index, item in
                    if index == 0 || !Calendar.current.isDate(item.date, inSameDayAs: conversation.items[index - 1].date) {
                        Text(Times.day(item.date)).font(.small).foregroundStyle(Palette.muted).padding(.vertical, 8)
                    }
                    Bubble(
                        model: model, conversation: conversation, item: item, isLast: index == conversation.items.count - 1, newLine: changes[item.id]
                    )
                }
                if let last = conversation.last, let code = last.code { CodeCard(model: model, item: last, code: code) }
            }
            .padding(EdgeInsets(top: 20, leading: 24, bottom: 20, trailing: 24))
        }
        .defaultScrollAnchor(.bottom)
        .defaultScrollAnchor(.bottom, for: .alignment)
    }
}

/// The code of the last text, large, with its button.
private struct CodeCard: View {
    let model: AppModel
    let item: ChatItem
    let code: String

    var body: some View {
        HStack {
            HStack(spacing: 20) {
                Text(CodeDetector.display(code)).font(.code(24)).foregroundStyle(Palette.ink).textSelection(.enabled)
                Button { model.copyCode(item) } label: {
                    let isCopied = model.copiedID == item.id
                    Label(isCopied ? L("Copied") : L("Copy code"), systemImage: isCopied ? "checkmark" : "square.on.square")
                }
                .buttonStyle(FilledButton(tone: .code, height: 44, padding: 18, radius: 12))
            }
            .padding(EdgeInsets(top: 10, leading: 18, bottom: 10, trailing: 10))
            .background(Palette.codeSoft, in: RoundedRectangle(cornerRadius: 16, style: .continuous))
            Spacer(minLength: 0)
        }
        .padding(.top, 4)
    }
}

private struct Bubble: View {
    let model: AppModel
    let conversation: Conversation
    let item: ChatItem
    let isLast: Bool
    /// The line, when it is not the one of the text before.
    let newLine: Line?

    var body: some View {
        VStack(alignment: item.isIncoming ? .leading : .trailing, spacing: 3) {
            if conversation.isGroup, item.isIncoming, let from = item.from {
                Text(model.inbox.name(of: from) ?? Addresses.format(from)).font(.tiny).foregroundStyle(Palette.muted).padding(.leading, 15)
            }
            ForEach(item.attachments) { AttachmentView(model: model, attachment: $0) }
            if !item.body.isEmpty {
                Text(item.body)
                    .font(.system(size: 15)).lineSpacing(2).textSelection(.enabled)
                    .foregroundStyle(item.isIncoming ? Palette.ink : .white)
                    .padding(EdgeInsets(top: 9, leading: 15, bottom: 9, trailing: 15))
                    .background(item.isIncoming ? Palette.mist : Palette.bubbleOut, in: shape)
            }
            if let caption { status(caption) }
            if let newLine { LineLabel(line: newLine).font(.tiny).foregroundStyle(Palette.muted).padding(.horizontal, 4) }
        }
        .opacity(item.isDeleting ? 0.45 : isWaiting ? 0.8 : 1)
        .frame(maxWidth: 520, alignment: item.isIncoming ? .leading : .trailing)
        .padding(item.isIncoming ? .trailing : .leading, 60)
        .frame(maxWidth: .infinity, alignment: item.isIncoming ? .leading : .trailing)
        .contextMenu { menu }
        .help(item.date.formatted(Date.FormatStyle(date: .abbreviated, time: .shortened, locale: Localizer.shared.locale)))
    }

    private var shape: UnevenRoundedRectangle {
        UnevenRoundedRectangle(
            topLeadingRadius: 18, bottomLeadingRadius: item.isIncoming ? 5 : 18, bottomTrailingRadius: item.isIncoming ? 18 : 5, topTrailingRadius: 18,
            style: .continuous
        )
    }

    private var isWaiting: Bool { [.waitingServer, .waitingPhone, .sending].contains(item.delivery) }

    private var caption: String? {
        if item.isDeleting { return L("Waiting for the phone to delete it") }
        return switch item.delivery {
        case nil: nil
        case .waitingServer: L("Waiting for the connection")
        case .waitingPhone where model.phone?.online == true: L("Waiting for the phone")
        case .waitingPhone: L("Goes out when your phone is back")
        case .sending: L("Sending")
        case .sent where isLast: L("Sent")
        case .delivered where isLast: L("Delivered")
        case .sent, .delivered: nil
        case .failed, .expired, .uncertain: model.problem(item)
        }
    }

    private func status(_ caption: String) -> some View {
        let isProblem = item.delivery?.needsAttention == true
        let words = HStack(spacing: 8) {
            if isProblem { Image(systemName: "exclamationmark.circle") } else if isWaiting { Image(systemName: "clock") }
            Text(caption)
        }
        let links = HStack(spacing: 8) {
            if isProblem, item.attachments.isEmpty {
                link(L("Try again")) { model.retry(item) }
                if let otherLine { link(L("Send with \(otherLine.name)")) { model.retry(item, with: otherLine) } }
            }
            if isProblem, item.commandID != nil { link(L("Remove")) { model.remove(item) } }
            if canCancel { link(L("Cancel")) { model.cancel(item) } }
        }
        // The names of two lines may not fit in one row.
        return ViewThatFits(in: .horizontal) {
            HStack(spacing: 8) { words; links }
            VStack(alignment: .trailing, spacing: 3) { words; links }
        }
        .font(.tiny)
        .foregroundStyle(isProblem ? Palette.danger : Palette.muted)
        .padding(.horizontal, 4)
    }

    /// Only for a text that its own line could not send.
    private var otherLine: Line? {
        if case .failed = item.delivery { model.inbox.otherLine(than: item) } else { nil }
    }

    private var canCancel: Bool { item.delivery == .waitingServer || item.delivery == .waitingPhone }

    private func link(_ title: String, _ action: @escaping () -> Void) -> some View {
        Button(title, action: action).buttonStyle(.plain).fontWeight(.semibold).foregroundStyle(Palette.teal)
    }

    @ViewBuilder private var menu: some View {
        if !item.body.isEmpty { Button(L("Copy text")) { model.copyText(item.body) } }
        if item.code != nil { Button(L("Copy code")) { model.copyCode(item) } }
        if item.commandID == nil {
            Divider()
            Button(L("Delete text…"), role: .destructive) { model.confirmation = .deleteMessage(item.id) }.disabled(item.isDeleting)
        }
    }
}

private struct AttachmentView: View {
    let model: AppModel
    let attachment: Attachment
    @State private var image: NSImage?
    @State private var hasFailed = false

    var body: some View {
        Group {
            if let image {
                Image(nsImage: image).resizable().scaledToFit().frame(maxWidth: 280, maxHeight: 280)
                    .clipShape(RoundedRectangle(cornerRadius: 16, style: .continuous))
                    .accessibilityLabel(L("Photo"))
            } else {
                HStack(spacing: 10) {
                    Image(systemName: attachment.isImage ? "photo" : "doc")
                    VStack(alignment: .leading, spacing: 0) {
                        Text(attachment.name.isEmpty ? L("File") : attachment.name).lineLimit(1)
                        Text(hasFailed ? L("Could not be opened") : Int64(attachment.size).formatted(.byteCount(style: .file).locale(Localizer.shared.locale)))
                            .font(.tiny).foregroundStyle(Palette.muted)
                    }
                    Button(L("Save…")) { model.save(attachment) }.buttonStyle(.plain).fontWeight(.semibold).foregroundStyle(Palette.teal)
                }
                .font(.small)
                .padding(EdgeInsets(top: 9, leading: 15, bottom: 9, trailing: 15))
                .background(Palette.mist, in: RoundedRectangle(cornerRadius: 16, style: .continuous))
            }
        }
        .contextMenu { Button(L("Save…")) { model.save(attachment) } }
        .task(id: attachment.id) {
            guard attachment.isImage else { return }
            image = await model.image(attachment)
            hasFailed = image == nil && !Task.isCancelled
        }
    }
}

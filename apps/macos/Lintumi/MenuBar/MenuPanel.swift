import LintumiKit
import SwiftUI

struct MenuPanel: View {
    let model: AppModel
    let updater: Updater
    let close: () -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            header
            if model.phase == .linked { linked } else { unlinked }
            Spacer(minLength: 0)
            if let version = updater.availableVersion {
                Button(L("Update to \(version)")) { close(); updater.check() }.buttonStyle(FilledButton(tone: .mist, height: 36, fills: true))
            }
            HStack(spacing: 8) {
                Button(L("Open lintumi")) { close(); model.showMain() }
                    .buttonStyle(FilledButton(tone: .mist, height: 44, padding: 8, radius: 11, fills: true))
                if model.phase == .linked {
                    Button { close(); model.writeNew() } label: { Label(L("New text"), systemImage: "pencil") }
                        .buttonStyle(FilledButton(height: 44, padding: 8, radius: 11, fills: true))
                }
            }
        }
        .font(.label)
        .foregroundStyle(Palette.ink)
        .padding(16)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(Palette.surface.ignoresSafeArea())
        .environment(\.locale, Localizer.shared.locale)
    }

    private var header: some View {
        HStack(spacing: 10) {
            BirdBadge(size: 30)
            Text(verbatim: "lintumi").font(.system(size: 15, weight: .bold))
            Spacer()
            if model.phase == .linked { Text(model.phoneTitle).font(.small).foregroundStyle(Palette.muted) }
            Menu {
                Button(L("Settings…")) { close(); model.showSettings(nil) }
                if updater.isAvailable { Button(L("Check for updates…")) { close(); updater.check() } }
                Divider()
                Button(L("Quit lintumi")) { NSApp.terminate(nil) }
            } label: {
                Image(systemName: "gearshape").foregroundStyle(Palette.muted).frame(width: 28, height: 28).contentShape(Rectangle())
            }
            .menuStyle(.button).buttonStyle(.plain).menuIndicator(.hidden).fixedSize()
            .accessibilityLabel(L("Settings"))
        }
        .padding(.bottom, 6)
    }

    @ViewBuilder private var linked: some View {
        let codes = model.inbox.codes(since: Date().addingTimeInterval(-86_400)).prefix(2)
        let recent = model.inbox.hits(filter: .all).filter { $0.conversation.lastCode == nil }.prefix(codes.isEmpty ? 6 : 3)
        if !codes.isEmpty {
            title(L("Recent codes"))
            ForEach(codes) { CodeRow(item: $0, sender: model.inbox.conversation($0.conversationID)?.title ?? "", model: model) }
        }
        title(L("Messages")).padding(.top, codes.isEmpty ? 0 : 8)
        if recent.isEmpty { Text(L("Nothing here")).foregroundStyle(Palette.muted) }
        VStack(spacing: 0) {
            ForEach(recent) { hit in
                Button { close(); model.open(hit.conversation) } label: {
                    MenuRow(conversation: hit.conversation, line: model.inbox.line(of: hit.conversation))
                }
                .buttonStyle(.plain)
            }
        }
    }

    private var unlinked: some View {
        Placeholder(symbol: "qrcode", text: L("Link this Mac to your phone"))
    }

    private func title(_ text: String) -> some View { Text(text).font(.system(size: 13, weight: .semibold)).foregroundStyle(Palette.muted) }
}

private struct MenuRow: View {
    let conversation: Conversation
    let line: Line?

    var body: some View {
        HStack(spacing: 11) {
            Avatar(conversation, size: 36)
            VStack(alignment: .leading, spacing: 1) {
                HStack(spacing: 8) {
                    Text(conversation.title).fontWeight(.semibold)
                    Spacer(minLength: 0)
                    if let line { LineGlyph(line: line) }
                    if let date = conversation.last?.date { Text(Times.short(date)).font(.tiny).foregroundStyle(Palette.muted) }
                }
                if let last = conversation.last {
                    Text(last.isIncoming ? last.body : L("You: \(last.body)")).font(.small).foregroundStyle(Palette.muted)
                }
            }
            .lineLimit(1)
        }
        .padding(EdgeInsets(top: 9, leading: 4, bottom: 9, trailing: 4))
        .contentShape(Rectangle())
        .accessibilityElement(children: .combine)
    }
}

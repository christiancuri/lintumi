import LintumiKit
import SwiftUI

struct RootView: View {
    @Bindable var model: AppModel

    var body: some View {
        Group {
            switch model.phase {
            case .starting: Palette.background
            case .unlinked: LinkView(model: model)
            case .linked: MainView(model: model)
            }
        }
        .environment(\.locale, Localizer.shared.locale)
        .confirming(model)
    }
}

struct MainView: View {
    @Bindable var model: AppModel

    var body: some View {
        HStack(spacing: 0) {
            NavView(model: model).frame(width: 212)
            Divider().overlay(Palette.line)
            ListColumn(model: model).frame(width: 348)
            Divider().overlay(Palette.line)
            Group {
                if model.isWritingNew {
                    NewTextView(model: model)
                } else if let conversation = model.current {
                    ThreadView(model: model, conversation: conversation).id(conversation.id)
                } else {
                    Placeholder(symbol: "bubble.left.and.bubble.right", text: L("Choose a conversation"))
                }
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity)
            .overlay(alignment: .top) { NoticeBar(model: model) }
        }
        .font(.label)
        .foregroundStyle(Palette.ink)
        .background(Palette.background)
    }
}

struct Placeholder: View {
    let symbol: String
    let text: String

    var body: some View {
        VStack(spacing: 12) {
            Image(systemName: symbol).font(.system(size: 30, weight: .light))
            Text(text)
        }
        .foregroundStyle(Palette.muted)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }
}

/// Says why something did not work, until it is read.
struct NoticeBar: View {
    let model: AppModel

    var body: some View {
        if let notice = model.notice {
            HStack(spacing: 12) {
                Image(systemName: "exclamationmark.circle")
                Text(notice)
                Button { model.notice = nil } label: { Image(systemName: "xmark").frame(width: 24, height: 24).contentShape(Rectangle()) }
                    .buttonStyle(.plain).accessibilityLabel(L("Close"))
            }
            .font(.small)
            .foregroundStyle(Palette.onInk)
            .padding(EdgeInsets(top: 8, leading: 14, bottom: 8, trailing: 8))
            .background(Palette.ink, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
            .padding(16)
            .task(id: notice) {
                try? await Task.sleep(for: .seconds(8))
                if !Task.isCancelled { model.notice = nil }
            }
        }
    }
}

extension View {
    /// Asks before deleting or unlinking.
    func confirming(_ model: AppModel) -> some View { modifier(ConfirmationAlert(model: model)) }
}

private struct ConfirmationAlert: ViewModifier {
    let model: AppModel

    func body(content: Content) -> some View {
        let pending = model.confirmation
        content.alert(title(pending), isPresented: Binding(get: { model.confirmation != nil }, set: { if !$0 { model.confirmation = nil } })) {
            Button(pending == .unlink ? L("Unlink") : L("Delete"), role: .destructive) { if let pending { model.confirm(pending) } }
            Button(L("Cancel"), role: .cancel) {}
        } message: {
            Text(message(pending))
        }
    }

    private func title(_ confirmation: AppModel.Confirmation?) -> String {
        switch confirmation {
        case .deleteConversation: L("Delete this conversation?")
        case .deleteMessage: L("Delete this text?")
        case .unlink: L("Unlink this Mac?")
        case nil: ""
        }
    }

    private func message(_ confirmation: AppModel.Confirmation?) -> String {
        switch confirmation {
        case .deleteConversation: L("All its texts are deleted from the phone and from every linked device. This cannot be undone.")
        case .deleteMessage: L("It is deleted from the phone and from every linked device. This cannot be undone.")
        case .unlink: L("The texts leave this Mac and stay on your phone. To use lintumi here again, link it again.")
        case nil: ""
        }
    }
}

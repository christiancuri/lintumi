import LintumiKit
import SwiftUI

/// The card over other apps: a code, a sign-in link, or a word about a text that waits.
struct PopupCard: View {
    enum Kind: Equatable {
        case code(String), copied, link(URL), waiting
    }

    /// Who it is from, or the explanation.
    struct Source: Equatable {
        var text: String
        var rows = 1
    }

    struct Content: Equatable {
        var kind: Kind
        var source: Source
    }

    static let width: CGFloat = 360

    let content: Content
    var action: () -> Void = {}

    var body: some View {
        HStack(spacing: 14) {
            Image(systemName: symbol)
                .font(.system(size: 16)).foregroundStyle(Palette.muted)
                .frame(width: 42, height: 42)
                .overlay(Circle().strokeBorder(content.kind == .waiting ? Palette.teal : Palette.code, lineWidth: 3))
                .accessibilityHidden(true)
            VStack(alignment: .leading, spacing: 1) {
                switch content.kind {
                case let .code(code):
                    source
                    Text(CodeDetector.display(code)).font(.code(22)).fixedSize()
                case .copied:
                    source
                    title(L("Code copied"))
                case .link:
                    source
                    title(L("Sign-in link"))
                case .waiting:
                    title(L("Not sent yet"))
                    Text(content.source.text).font(.small).foregroundStyle(Palette.muted).fixedSize(horizontal: false, vertical: true)
                }
            }
            Spacer(minLength: 0)
            if let button {
                Button(action: action) { Label(button.title, systemImage: button.symbol).labelStyle(CardLabel()) }
                    .buttonStyle(FilledButton(tone: .ink, padding: 13)).fixedSize()
                    .help(help)
            }
        }
        .foregroundStyle(Palette.ink)
        .padding(14)
        .frame(width: Self.width)
        .background(Palette.surface, in: RoundedRectangle(cornerRadius: 18, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 18, style: .continuous).strokeBorder(Palette.line))
        .accessibilityElement(children: .contain)
    }

    private var source: some View {
        Text(content.source.text).font(.tiny).foregroundStyle(Palette.muted).lineLimit(content.source.rows).fixedSize(horizontal: false, vertical: true)
    }

    private func title(_ text: String) -> some View { Text(text).font(.system(size: 16, weight: .semibold)).lineLimit(1) }

    private var symbol: String {
        switch content.kind {
        case .code: "number"
        case .copied: "checkmark"
        case .link: "link"
        case .waiting: "clock"
        }
    }

    private var button: (title: String, symbol: String)? {
        switch content.kind {
        case .code: (L("Copy Code"), "square.on.square")
        case .link: (L("Open Link"), "arrow.up.right.square")
        case .copied, .waiting: nil
        }
    }

    /// Where a link goes, before it is opened.
    private var help: String {
        if case let .link(url) = content.kind { url.host() ?? "" } else { "" }
    }
}

private struct CardLabel: LabelStyle {
    func makeBody(configuration: Configuration) -> some View {
        HStack(spacing: 7) {
            configuration.icon.font(.system(size: 12, weight: .semibold))
            configuration.title.font(.system(size: 13, weight: .semibold))
        }
    }
}

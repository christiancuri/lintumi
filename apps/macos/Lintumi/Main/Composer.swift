import LintumiKit
import SwiftUI

/// Where a text is written. Return sends, Option-Return starts a line.
struct Composer: View {
    @Binding var text: String
    let prompt: String
    let model: AppModel
    /// Nil for a new text.
    let conversation: Conversation?
    let send: () -> Void

    private var isEmpty: Bool { text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty }

    var body: some View {
        HStack(alignment: .bottom, spacing: 10) {
            HStack(alignment: .bottom, spacing: 8) {
                TextField("", text: $text, prompt: Text(prompt).foregroundStyle(Palette.muted), axis: .vertical)
                    .textFieldStyle(.plain).font(.system(size: 15)).lineLimit(1...8)
                    .onSubmit(send)
                    .padding(.vertical, 16)
                    .accessibilityLabel(L("Message"))
                sim
            }
            .padding(EdgeInsets(top: 0, leading: 18, bottom: 0, trailing: 6))
            .background(Palette.surface, in: RoundedRectangle(cornerRadius: 18, style: .continuous))
            .overlay(RoundedRectangle(cornerRadius: 18, style: .continuous).strokeBorder(Palette.line))
            Button(action: send) {
                Image(systemName: "arrow.up").font(.system(size: 18, weight: .semibold)).foregroundStyle(Palette.onTeal)
                    .frame(width: 52, height: 52)
                    .background(Palette.teal, in: RoundedRectangle(cornerRadius: 18, style: .continuous))
            }
            .buttonStyle(.plain)
            .accessibilityLabel(L("Send"))
            .disabled(isEmpty)
        }
        .padding(EdgeInsets(top: 0, leading: 24, bottom: 24, trailing: 24))
    }

    /// Which SIM it goes out with. Nothing when there is no choice.
    @ViewBuilder private var sim: some View {
        if let line = model.line(for: conversation) {
            Menu {
                ForEach(model.inbox.linesInPhone) { choice in
                    Toggle(isOn: Binding(get: { choice == line }, set: { _ in model.choose(choice, for: conversation) })) {
                        Text(choice.name)
                        if let number = choice.number { Text(Addresses.format(number)) }
                    }
                }
            } label: {
                LineLabel(line: line)
            }
            .menuStyle(.button).menuIndicator(.hidden)
            .buttonStyle(FilledButton(tone: .mist, height: 38, padding: 14, radius: 12))
            .padding(.bottom, 7)
            .help(L("Sends from \(line.name). Click to change"))
            .accessibilityLabel(L("Sends from \(line.name). Click to change"))
        } else if let slot = model.slot(for: conversation) {
            Button { model.swapSIM(for: conversation) } label: { Text("SIM \(String(slot))") }
                .buttonStyle(FilledButton(tone: .mist, height: 38, padding: 14, radius: 12))
                .padding(.bottom, 7)
                .help(L("Sends from \("SIM \(slot)"). Click to change"))
        }
    }
}

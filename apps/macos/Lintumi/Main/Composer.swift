import SwiftUI

/// Where a text is written. Return sends, Option-Return starts a line.
struct Composer: View {
    @Binding var text: String
    let prompt: String
    /// Nil hides the choice: the phone has one SIM.
    let sim: Int?
    let swapSIM: () -> Void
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
                if let sim {
                    Button(action: swapSIM) { Text("SIM \(String(sim))") }
                        .buttonStyle(FilledButton(tone: .mist, height: 38, padding: 14, radius: 12))
                        .padding(.bottom, 7)
                        .help(L("Sends from SIM \(String(sim)). Click to change"))
                }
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
}

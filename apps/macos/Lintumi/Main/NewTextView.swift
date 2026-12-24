import LintumiKit
import SwiftUI

/// A text to somebody without an open conversation: people first, then the words.
struct NewTextView: View {
    @Bindable var model: AppModel
    @State private var typed = ""
    @FocusState private var isTyping: Bool

    var body: some View {
        VStack(spacing: 0) {
            HStack {
                Text(L("New text")).font(.system(size: 17, weight: .semibold))
                Spacer()
                Button(L("Cancel")) { model.isWritingNew = false }.buttonStyle(FilledButton(tone: .mist))
                    .keyboardShortcut(.cancelAction)
            }
            .padding(EdgeInsets(top: 18, leading: 24, bottom: 14, trailing: 24))
            Divider().overlay(Palette.line)
            to
            Divider().overlay(Palette.line)
            suggestions
            Composer(
                text: Binding(get: { model.drafts["new"] ?? "" }, set: { model.drafts["new"] = $0 }),
                prompt: L("Message"), sim: model.sim(for: nil), swapSIM: { model.swapSIM(for: nil) }, send: send
            )
        }
        .onAppear { isTyping = model.recipients.isEmpty }
    }

    private var to: some View {
        HStack(spacing: 8) {
            Text(L("To")).foregroundStyle(Palette.muted)
            ForEach(model.recipients) { person in
                Button { model.recipients.removeAll { $0 == person } } label: {
                    HStack(spacing: 6) {
                        Text(person.name).fontWeight(.medium).lineLimit(1)
                        Image(systemName: "xmark").font(.system(size: 9, weight: .bold))
                    }
                    .padding(.horizontal, 12).frame(height: 30)
                    .background(Palette.tealSoft, in: Capsule())
                }
                .buttonStyle(.plain)
                .accessibilityLabel(L("Remove \(person.name)"))
            }
            TextField("", text: $typed, prompt: Text(L("Name or number")).foregroundStyle(Palette.muted))
                .textFieldStyle(.plain).focused($isTyping).onSubmit(addTyped)
                .frame(minWidth: 120)
                .accessibilityLabel(L("Name or number"))
        }
        .padding(EdgeInsets(top: 12, leading: 24, bottom: 12, trailing: 24))
    }

    private var suggestions: some View {
        ScrollView {
            LazyVStack(spacing: 2) {
                if let number {
                    Button { add(number) } label: {
                        HStack(spacing: 12) {
                            Image(systemName: "number").frame(width: 42, height: 42).background(Palette.mist, in: Circle())
                            Text(L("Text \(number.name)")).font(.system(size: 15, weight: .medium))
                            Spacer()
                        }
                        .padding(10).contentShape(Rectangle())
                    }
                    .buttonStyle(.plain)
                }
                if model.recipients.isEmpty || !typed.isEmpty {
                    ForEach(people) { person in Button { add(person) } label: { PersonRow(person: person) }.buttonStyle(.plain) }
                }
            }
            .padding(EdgeInsets(top: 8, leading: 14, bottom: 8, trailing: 14))
        }
        .frame(maxHeight: .infinity)
    }

    private var people: [Person] {
        model.inbox.people(matching: typed).filter { Addresses.canReply($0.address) && !model.recipients.contains($0) }
    }

    /// What was typed, when it is a number.
    private var number: Person? {
        let text = typed.trimmingCharacters(in: .whitespaces)
        let isNumber = text.contains(where: \.isNumber) && text.allSatisfy { $0.isNumber || " +-().".contains($0) }
        return isNumber ? Person(name: Addresses.format(text), address: text) : nil
    }

    private func addTyped() {
        if let person = number ?? people.first, !typed.isEmpty { add(person) }
    }

    private func add(_ person: Person) {
        model.recipients.append(person)
        typed = ""
    }

    private func send() {
        addTyped()
        model.sendNew()
    }
}

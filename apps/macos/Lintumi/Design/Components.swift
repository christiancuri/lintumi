import LintumiKit
import SwiftUI

extension Font {
    static let label = Font.system(size: 14)
    static let small = Font.system(size: 13)
    static let tiny = Font.system(size: 12)
    static func code(_ size: CGFloat) -> Font { .system(size: size, weight: .semibold, design: .monospaced) }
}

/// A filled button of the design, with its own radius and height.
struct FilledButton: ButtonStyle {
    enum Tone { case teal, mist, ink, code }

    var tone = Tone.teal
    var height: CGFloat = 36
    var padding: CGFloat = 16
    var radius: CGFloat = 10
    var fills = false

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .font(.system(size: height > 40 ? 14 : 13.5, weight: .semibold))
            .lineLimit(1)
            .foregroundStyle(foreground)
            .padding(.horizontal, padding)
            .frame(maxWidth: fills ? .infinity : nil)
            .frame(height: height)
            .background(background, in: RoundedRectangle(cornerRadius: radius, style: .continuous))
            .opacity(configuration.isPressed ? 0.8 : 1)
            .contentShape(RoundedRectangle(cornerRadius: radius))
    }

    private var background: Color {
        switch tone {
        case .teal: Palette.teal
        case .mist: Palette.mist
        case .ink: Palette.ink
        case .code: Palette.code
        }
    }

    private var foreground: Color {
        switch tone {
        case .teal: Palette.onTeal
        case .mist: Palette.ink
        case .ink: Palette.onInk
        case .code: Palette.onCode
        }
    }
}

struct Avatar: View {
    enum Tone: CaseIterable { case pink, blue, olive, teal, grey, code }

    let text: String
    let tone: Tone
    var size: CGFloat = 42

    init(_ conversation: Conversation, size: CGFloat = 42) {
        let initials = conversation.isKnown || !conversation.canReply ? Addresses.initials(conversation.title) : nil
        self.size = size
        if conversation.isGroup {
            text = String(conversation.addresses.count)
            tone = .grey
        } else if conversation.lastCode != nil {
            text = "#"
            tone = conversation.unread > 0 ? .code : .grey
        } else {
            text = initials ?? "?"
            tone = initials != nil && conversation.isPerson ? Self.tone(conversation.title) : .grey
        }
    }

    init(name: String, size: CGFloat = 42) {
        let initials = Addresses.initials(name)
        text = initials ?? "?"
        tone = initials == nil ? .grey : Self.tone(name)
        self.size = size
    }

    /// The same sum as the phone, so that a person has one color everywhere.
    private static func tone(_ name: String) -> Tone {
        let hash = name.utf16.reduce(Int32(0)) { $0 &* 31 &+ Int32($1) }
        return [.pink, .blue, .olive, .teal][Int(((hash % 4) + 4) % 4)]
    }

    var body: some View {
        Text(text)
            .font(.system(size: size > 40 ? 14 : 12, weight: .semibold))
            .foregroundStyle(colors.1)
            .frame(width: size, height: size)
            .background(colors.0, in: Circle())
            .accessibilityHidden(true)
    }

    private var colors: (Color, Color) {
        switch tone {
        case .pink: (Palette.dynamic(0xF6DDE8, 0x4B2036), Palette.dynamic(0x83264F, 0xFFC4DC))
        case .blue: (Palette.dynamic(0xDDE6FB, 0x1E2F5C), Palette.dynamic(0x23438F, 0xC2D2FF))
        case .olive: (Palette.dynamic(0xE6E9C9, 0x363B14), Palette.dynamic(0x4C5210, 0xDDE4A0))
        case .teal: (Palette.dynamic(0xD8EEEB, 0x12403C), Palette.dynamic(0x0A5450, 0xA6E8E1))
        case .grey: (Palette.dynamic(0xE2E8E6, 0x263532), Palette.dynamic(0x3D4B48, 0xC3D0CD))
        case .code: (Palette.dynamic(0xFFE3CC, 0x4A2A12), Palette.dynamic(0x7A3100, 0xFFCDA6))
        }
    }
}

/// A small SIM in the color of its line. Alone, it says the name to a pointer and to VoiceOver.
struct LineGlyph: View {
    let line: Line
    var size: CGFloat = 11

    var body: some View {
        Image(systemName: "simcard.fill").font(.system(size: size)).foregroundStyle(Palette.sim(line.color))
            .help(line.name).accessibilityLabel(line.name)
    }
}

/// The glyph and the name of a line.
struct LineLabel: View {
    let line: Line

    var body: some View {
        HStack(spacing: 4) {
            LineGlyph(line: line).accessibilityHidden(true)
            Text(line.name).lineLimit(1)
        }
    }
}

/// The switch of the design.
struct TealSwitch: ToggleStyle {
    func makeBody(configuration: Configuration) -> some View {
        Button { configuration.isOn.toggle() } label: {
            Capsule()
                .fill(configuration.isOn ? Palette.brand : Palette.switchOff)
                .frame(width: 44, height: 26)
                .overlay(alignment: configuration.isOn ? .trailing : .leading) { Circle().fill(.white).frame(width: 20, height: 20).padding(3) }
                .animation(.easeOut(duration: 0.15), value: configuration.isOn)
        }
        .buttonStyle(.plain)
        .accessibilityRepresentation { Toggle(isOn: configuration.$isOn) { configuration.label } }
    }
}

/// One code on orange, with its sender and a copy button: the menu bar panel and the list of codes.
struct CodeRow: View {
    let item: ChatItem
    let sender: String
    let model: AppModel

    var body: some View {
        HStack(spacing: 12) {
            VStack(alignment: .leading, spacing: 0) {
                Text("\(source), \(Times.short(item.date))").font(.tiny).foregroundStyle(Palette.codeInk)
                    .lineLimit(line == nil ? 1 : 2).fixedSize(horizontal: false, vertical: true)
                Text(CodeDetector.display(item.code ?? "")).font(.code(18)).foregroundStyle(Palette.ink)
            }
            Spacer(minLength: 0)
            Button { model.copyCode(item) } label: {
                Image(systemName: model.copiedID == item.id ? "checkmark" : "square.on.square")
                    .font(.system(size: 15, weight: .medium)).foregroundStyle(Palette.codeInk)
                    .frame(width: 44, height: 44).contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .help(L("Copy code"))
            .accessibilityLabel(L("Copy the code from \(sender)"))
        }
        .padding(EdgeInsets(top: 8, leading: 12, bottom: 8, trailing: 6))
        .background(Palette.codeSoft, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
    }

    private var line: Line? { model.inbox.line(of: item) }
    private var source: String { line.map { L("\(sender), to \($0.name)") } ?? sender }
}

/// Dates as people say them, in the language of the app.
@MainActor
enum Times {
    private static var locale: Locale { Localizer.shared.locale }

    private static var calendar: Calendar {
        var calendar = Calendar.current
        calendar.locale = locale
        return calendar
    }

    static func time(_ date: Date) -> String { date.formatted(Date.FormatStyle(date: .omitted, time: .shortened, locale: locale)) }

    /// The time today, the weekday this week, else the day.
    static func short(_ date: Date, now: Date = Date()) -> String {
        if calendar.isDateInToday(date) { return time(date) }
        if calendar.isDateInYesterday(date) { return L("Yesterday") }
        let style = Date.FormatStyle(locale: locale)
        if now.timeIntervalSince(date) < 6 * 86_400 { return date.formatted(style.weekday(.abbreviated)) }
        let sameYear = calendar.isDate(date, equalTo: now, toGranularity: .year)
        return date.formatted(sameYear ? style.day().month(.abbreviated) : style.day().month(.twoDigits).year(.twoDigits))
    }

    static func day(_ date: Date) -> String {
        if calendar.isDateInToday(date) { return L("Today") }
        if calendar.isDateInYesterday(date) { return L("Yesterday") }
        return date.formatted(Date.FormatStyle(locale: locale).weekday(.wide).day().month(.wide))
    }

    static func synced(_ date: Date?) -> String {
        guard let date else { return L("Not synced yet") }
        return Date().timeIntervalSince(date) < 60 ? L("Synced just now") : L("Synced at \(short(date))")
    }
}

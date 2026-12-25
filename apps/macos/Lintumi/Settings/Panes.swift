import LintumiKit
import ServiceManagement
import SwiftUI

struct GeneralPane: View {
    @Bindable var preferences: Preferences
    @Bindable var updater: Updater
    @State private var opensAtLogin = SMAppService.mainApp.status == .enabled
    @State private var needsApproval = SMAppService.mainApp.status == .requiresApproval

    var body: some View {
        Card {
            SwitchRow(
                title: L("Open at login"),
                detail: needsApproval ? L("Allow lintumi in System Settings, under Login Items") : L("Codes show up without opening anything"),
                isOn: Binding(get: { opensAtLogin }, set: setLogin)
            )
            SettingRow(title: L("Language")) {
                Choice(options: [(.system, L("System")), (.english, "English"), (.portuguese, "Português")], selection: $preferences.language)
            }
            SettingRow(title: L("Theme")) {
                Choice(options: [(.system, L("System")), (.light, L("Light")), (.dark, L("Dark"))], selection: $preferences.theme)
            }
            if updater.isAvailable {
                SwitchRow(title: L("Update automatically"), detail: L("Checks every hour"), isOn: $updater.checksAutomatically)
                SettingRow(title: L("Version \(AboutPane.version)")) { UpdateButton(updater: updater) }
            }
        }
    }

    private func setLogin(_ isOn: Bool) {
        do {
            if isOn { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }
        } catch {
            log.error("login item: \(String(describing: type(of: error)), privacy: .public)")
        }
        opensAtLogin = SMAppService.mainApp.status == .enabled
        needsApproval = SMAppService.mainApp.status == .requiresApproval
        if needsApproval { SMAppService.openSystemSettingsLoginItems() }
    }
}

private struct UpdateButton: View {
    let updater: Updater

    var body: some View {
        if let version = updater.availableVersion {
            Button(L("Update to \(version)"), action: updater.check).buttonStyle(FilledButton())
        } else {
            Button(L("Check for updates…"), action: updater.check).buttonStyle(FilledButton(tone: .mist))
        }
    }
}

struct NotificationsPane: View {
    let model: AppModel
    @Bindable var preferences: Preferences

    var body: some View {
        Card {
            if model.notificationAccess == .refused {
                SettingRow(title: L("macOS is not letting lintumi notify you"), detail: L("Allow it in System Settings, under Notifications")) {
                    Button(L("Open System Settings"), action: model.openNotificationSettings).buttonStyle(FilledButton()).fixedSize()
                }
            }
            SwitchRow(title: L("Notify about new texts"), detail: L("Codes and links have their own card"), isOn: $preferences.notifiesTexts)
            Group {
                SwitchRow(
                    title: L("Show the text in the notification"), detail: L("When off, it only says “New text”"), isOn: $preferences.showsNotificationText
                )
                SwitchRow(title: L("Play a sound"), isOn: $preferences.playsNotificationSound)
            }
            .disabled(!preferences.notifiesTexts)
            .opacity(preferences.notifiesTexts ? 1 : 0.45)
        }
        .onChange(of: preferences.notifiesTexts) { model.askForNotifications() }
        .onAppear { model.checkNotificationAccess() }
        // Back from System Settings.
        .onReceive(NotificationCenter.default.publisher(for: NSApplication.didBecomeActiveNotification)) { _ in model.checkNotificationAccess() }
    }
}

struct CodesPane: View {
    let model: AppModel
    @Bindable var preferences: Preferences

    var body: some View {
        VStack(spacing: 0) {
            SettingRow(title: L("Where the pop-up shows"), detail: L("On the screen you are using, above the Dock")) {
                Button(L("Try it"), action: tryIt).buttonStyle(FilledButton(tone: .mist))
            }
            HStack {
                ForEach(PopupPosition.allCases, id: \.self) { position in
                    if position != PopupPosition.allCases.first { Spacer(minLength: 0) }
                    PositionButton(position: position, isOn: preferences.position == position) { preferences.position = position }
                }
            }
            .padding(EdgeInsets(top: 2, leading: 22, bottom: 20, trailing: 22))
            Divider().overlay(Palette.line)
            SettingRow(title: L("Close by itself after"), detail: L("The pointer over the card keeps it open")) {
                Choice(options: PopupClock.choices.map { ($0, "\($0) s") }, selection: $preferences.popupSeconds)
            }
        }
        .background(Palette.surface, in: RoundedRectangle(cornerRadius: 16, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 16, style: .continuous).strokeBorder(Palette.line))

        Card {
            SwitchRow(
                title: L("Show codes over other apps"), detail: L("A small card with a copy button, without taking the focus"), isOn: $preferences.showsCodes
            )
            SwitchRow(title: L("Play a sound when a code arrives"), isOn: $preferences.playsSound)
            SwitchRow(title: L("Copy codes automatically"), detail: L("Skips the button. The card says what was copied"), isOn: $preferences.copiesCodes)
            SwitchRow(
                title: L("Clear the clipboard after 90 seconds"), detail: L("Only if you have not copied something else"), isOn: $preferences.clearsClipboard
            )
            SwitchRow(title: L("Mark as read on the phone after copying"), detail: L("The notification leaves the phone too"), isOn: $preferences.marksRead)
            SwitchRow(
                title: L("Hide codes while sharing the screen"), detail: L("The card stays out of calls and recordings"), isOn: $preferences.hidesFromSharing
            )
        }
    }

    /// The real card with a made-up code. Its button copies nothing.
    private func tryIt() {
        let source = model.source(L("Example"), sim: 1, line: model.line(for: nil))
        if preferences.playsSound { CodeSound.play() }
        model.popup.show(PopupCard.Content(kind: .code("123456"), source: source), preferences) {
            model.popup.show(model.copiedCard(source), preferences, duration: 3)
        }
    }
}

private struct PositionButton: View {
    let position: PopupPosition
    let isOn: Bool
    let action: () -> Void

    var body: some View {
        Button(action: action) {
            VStack(spacing: 8) {
                RoundedRectangle(cornerRadius: 12, style: .continuous).fill(Palette.deepTeal)
                    .frame(width: 118, height: 74)
                    .overlay(alignment: alignment) { RoundedRectangle(cornerRadius: 5).fill(.white).frame(width: 44, height: 13).padding(8) }
                    .padding(5)
                    .overlay { if isOn { RoundedRectangle(cornerRadius: 17, style: .continuous).strokeBorder(Palette.code, lineWidth: 3) } }
                    .padding(-5)
                Text(title).font(.system(size: 13, weight: isOn ? .semibold : .regular)).foregroundStyle(isOn ? Palette.ink : Palette.muted)
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityAddTraits(isOn ? .isSelected : [])
    }

    private var alignment: Alignment {
        switch position {
        case .topCenter: .top
        case .topRight: .topTrailing
        case .bottomCenter: .bottom
        case .bottomRight: .bottomTrailing
        }
    }

    private var title: String {
        switch position {
        case .topCenter: L("Top center")
        case .topRight: L("Top right")
        case .bottomCenter: L("Bottom center")
        case .bottomRight: L("Bottom right")
        }
    }
}

struct PhonePane: View {
    let model: AppModel

    var body: some View {
        if model.phase == .linked {
            Card {
                SettingRow(title: model.phoneTitle, detail: model.phoneDetail) { EmptyView() }
                SettingRow(title: L("Account"), detail: model.email) { EmptyView() }
                SettingRow(title: L("Server"), detail: model.preferences.server.host()) { EmptyView() }
                SettingRow(title: L("Unlink this Mac"), detail: L("The texts leave this Mac and stay on your phone")) {
                    Button(L("Unlink…")) { model.confirmation = .unlink }.buttonStyle(FilledButton(tone: .mist))
                }
            }
            HStack(alignment: .firstTextBaseline, spacing: 10) {
                Image(systemName: "lock")
                Text(L("Texts, numbers and names are encrypted between your phone and this Mac. Our server cannot read them."))
            }
            .font(.small).foregroundStyle(Palette.muted)
        } else {
            Card {
                SettingRow(title: L("Not linked yet"), detail: L("Scan a code with your phone to see your texts here")) {
                    Button(L("Link this Mac")) { model.showMain() }.buttonStyle(FilledButton())
                }
            }
        }
    }
}

struct AboutPane: View {
    let updater: Updater

    private static let source = URL(string: "https://github.com/christiancuri/lintumi")

    static var version: String { Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "" }

    var body: some View {
        Card {
            HStack(spacing: 14) {
                BirdBadge(size: 48)
                VStack(alignment: .leading, spacing: 1) {
                    Text(verbatim: "lintumi").font(.system(size: 17, weight: .bold))
                    Text(L("Version \(Self.version)")).font(.small).foregroundStyle(Palette.muted)
                }
                Spacer()
                if updater.isAvailable { UpdateButton(updater: updater) }
            }
            .padding(18)
            SettingRow(title: L("Source code"), detail: L("Free software, under the AGPL-3.0 license")) {
                if let source = Self.source { Link("GitHub", destination: source).foregroundStyle(Palette.teal) }
            }
        }
    }
}

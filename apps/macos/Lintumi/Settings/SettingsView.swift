import LintumiKit
import ServiceManagement
import SwiftUI

enum SettingsPane: CaseIterable { case general, notifications, codes, phone, about }

struct SettingsView: View {
    let model: AppModel
    let updater: Updater

    private var pane: SettingsPane { model.settingsPane }

    var body: some View {
        HStack(spacing: 0) {
            VStack(spacing: 2) {
                ForEach(SettingsPane.allCases, id: \.self) { item in
                    NavItem(symbol: item.symbol, title: item.title, isSelected: pane == item) { model.settingsPane = item }
                }
                Spacer()
            }
            .padding(EdgeInsets(top: 52, leading: 12, bottom: 16, trailing: 12))
            .frame(width: 211).frame(maxHeight: .infinity).background(Palette.nav)
            Divider().overlay(Palette.line)
            VStack(alignment: .leading, spacing: 18) {
                Text(pane.title).font(.system(size: 22, weight: .bold))
                switch pane {
                case .general: GeneralPane(preferences: model.preferences, updater: updater)
                case .notifications: NotificationsPane(model: model, preferences: model.preferences)
                case .codes: CodesPane(model: model, preferences: model.preferences)
                case .phone: PhonePane(model: model)
                case .about: AboutPane(updater: updater)
                }
                Spacer(minLength: 0)
            }
            .padding(EdgeInsets(top: 28, leading: 32, bottom: 28, trailing: 32))
            .frame(width: 720)
        }
        .font(.label)
        .foregroundStyle(Palette.ink)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(Palette.background)
        .environment(\.locale, Localizer.shared.locale)
        .confirming(model)
    }
}

extension SettingsPane {
    var symbol: String {
        switch self {
        case .general: "slider.horizontal.3"
        case .notifications: "bell"
        case .codes: "number"
        case .phone: "iphone.gen2"
        case .about: "info.circle"
        }
    }

    @MainActor var title: String {
        switch self {
        case .general: L("General")
        case .notifications: L("Notifications")
        case .codes: L("Codes")
        case .phone: L("Phone")
        case .about: L("About")
        }
    }
}

/// Rows in a rounded card, with a line between them.
struct Card<Content: View>: View {
    @ViewBuilder let content: Content

    var body: some View {
        VStack(spacing: 0) {
            Group(subviews: content) { rows in
                ForEach(rows) { row in
                    if row.id != rows.first?.id { Divider().overlay(Palette.line) }
                    row
                }
            }
        }
        .background(Palette.surface)
        .clipShape(RoundedRectangle(cornerRadius: 16, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 16, style: .continuous).strokeBorder(Palette.line))
    }
}

struct SettingRow<Control: View>: View {
    let title: String
    var detail: String?
    @ViewBuilder let control: Control

    var body: some View {
        HStack(spacing: 20) {
            VStack(alignment: .leading, spacing: 1) {
                Text(title).fontWeight(.semibold)
                if let detail { Text(detail).font(.small).foregroundStyle(Palette.muted).fixedSize(horizontal: false, vertical: true) }
            }
            Spacer(minLength: 0)
            control
        }
        .padding(EdgeInsets(top: 14, leading: 18, bottom: 14, trailing: 18))
    }
}

struct SwitchRow: View {
    let title: String
    var detail: String?
    @Binding var isOn: Bool

    var body: some View {
        SettingRow(title: title, detail: detail) { Toggle(title, isOn: $isOn).toggleStyle(TealSwitch()).labelsHidden() }
    }
}

/// A choice of a few, all in sight.
struct Choice<Value: Hashable>: View {
    let options: [(value: Value, title: String)]
    @Binding var selection: Value

    var body: some View {
        HStack(spacing: 2) {
            ForEach(options, id: \.value) { option in
                let isOn = selection == option.value
                Button { selection = option.value } label: {
                    Text(option.title).font(.system(size: 13, weight: .medium))
                        .padding(.horizontal, 13).frame(height: 30)
                        .foregroundStyle(isOn ? Palette.onInk : Palette.muted)
                        .background(isOn ? Palette.ink : .clear, in: Capsule()).contentShape(Capsule())
                }
                .buttonStyle(.plain).accessibilityAddTraits(isOn ? .isSelected : [])
            }
        }
        .padding(3)
        .background(Palette.mist, in: Capsule())
        .fixedSize()
    }
}

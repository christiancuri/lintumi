import LintumiKit
import SwiftUI

struct NavView: View {
    let model: AppModel

    var body: some View {
        VStack(alignment: .leading, spacing: 2) {
            ForEach(Section.allCases, id: \.self) { section in
                NavItem(symbol: section.symbol, title: section.title, badge: count(section), isSelected: model.section == section) {
                    model.section = section
                }
            }
            Spacer()
            PhoneCard(model: model)
        }
        .padding(EdgeInsets(top: 52, leading: 12, bottom: 16, trailing: 12))
        .frame(maxHeight: .infinity)
        .background(Palette.nav)
        .accessibilityElement(children: .contain)
    }

    private func count(_ section: Section) -> Int {
        switch section {
        case .messages: model.inbox.unread
        case .codes: model.inbox.codes(since: Date().addingTimeInterval(-86_400)).count
        case .contacts, .archive: 0
        }
    }
}

struct NavItem: View {
    let symbol: String
    let title: String
    var badge = 0
    let isSelected: Bool
    let action: () -> Void

    var body: some View {
        Button(action: action) {
            HStack(spacing: 12) {
                Image(systemName: symbol).font(.system(size: 15)).frame(width: 19)
                Text(title).fontWeight(.medium)
                Spacer(minLength: 0)
                if badge > 0 { Text(String(badge)).font(.small) }
            }
            .padding(.horizontal, 12)
            .frame(height: 44)
            .foregroundStyle(isSelected ? Palette.ink : Palette.muted)
            .background(isSelected ? Palette.navSelected : .clear, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityAddTraits(isSelected ? .isSelected : [])
    }
}

extension Section {
    var symbol: String {
        switch self {
        case .messages: "tray"
        case .codes: "number"
        case .contacts: "person"
        case .archive: "archivebox"
        }
    }

    @MainActor var title: String {
        switch self {
        case .messages: L("Messages")
        case .codes: L("Codes")
        case .contacts: L("Contacts")
        case .archive: L("Archive")
        }
    }
}

/// Whether texts can go out now.
struct PhoneCard: View {
    let model: AppModel

    var body: some View {
        // Redrawn every half minute: "just now" gets old.
        TimelineView(.periodic(from: .now, by: 30)) { _ in
            HStack(spacing: 12) {
                Image(systemName: model.isConnected ? "iphone.gen2" : "wifi.slash")
                    .font(.system(size: 19)).foregroundStyle(isUp ? Palette.teal : Palette.muted).frame(width: 22)
                VStack(alignment: .leading, spacing: 1) {
                    Text(model.phoneTitle).font(.system(size: 14, weight: .semibold))
                    Text(model.phoneDetail).font(.small).foregroundStyle(Palette.muted)
                }
                .lineLimit(1).minimumScaleFactor(0.85)
                Spacer(minLength: 0)
            }
            .padding(14)
            .background(isUp ? Palette.tealSoft : Palette.navSelected, in: RoundedRectangle(cornerRadius: 16, style: .continuous))
            .accessibilityElement(children: .combine)
        }
    }

    private var isUp: Bool { model.isConnected && model.phone?.online == true }
}

extension AppModel {
    var phoneTitle: String {
        guard isConnected else { return L("No connection") }
        return phone?.online == true ? L("Phone connected") : L("Phone offline")
    }

    var phoneDetail: String {
        guard isConnected else { return L("Trying again") }
        if phone?.online == true { return Times.synced(syncedAt) }
        return phone?.lastSeenAt.map { L("Last seen \(Times.short(Date(milliseconds: $0)))") } ?? L("Open lintumi on it")
    }
}

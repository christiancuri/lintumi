import AppKit
import LintumiKit
import SwiftUI

/// The colors of the design, light and dark. Teal is for people and actions, orange is only for codes.
enum Palette {
    static let background = dynamic(0xF5F8F7, 0x08100F)
    static let surface = dynamic(0xFFFFFF, 0x101A19)
    static let nav = dynamic(0xE9F0EE, 0x08100F)
    static let navSelected = dynamic(0xD9E3E0, 0x182523)
    static let mist = dynamic(0xE9F0EE, 0x182523)
    static let line = dynamic(0xD9E3E0, 0x263532)
    static let ink = dynamic(0x0B1614, 0xEAF2F0)
    static let onInk = dynamic(0xF5F8F7, 0x08100F)
    static let muted = dynamic(0x52625F, 0x93A5A1)
    static let teal = dynamic(0x0B7A75, 0x45C9BD)
    static let onTeal = dynamic(0xFFFFFF, 0x04211E)
    static let tealSoft = dynamic(0xD8EEEB, 0x12322F)
    static let bubbleOut = dynamic(0x0B7A75, 0x0F6B66)
    static let codeSoft = dynamic(0xFFEBDB, 0x33200F)
    static let codeInk = dynamic(0x9A3D00, 0xFFB27A)
    static let switchOff = dynamic(0x7C8D89, 0x52625F)
    static let danger = dynamic(0xA3261B, 0xFF9C8F)

    /// Marks the glyph of a line, never its words.
    static func sim(_ color: SIMColor) -> Color {
        switch color {
        case .blue: dynamic(0x2F6FDE, 0x7FA8F5)
        case .violet: dynamic(0x7A4FD0, 0xB39AF0)
        case .pink: dynamic(0xC23B7A, 0xF08DB8)
        case .green: dynamic(0x3F7D3A, 0x8CC587)
        case .gray: dynamic(0x5F6B76, 0xA3AEB8)
        }
    }

    // The same in both.
    static let brand = fixed(0x0B7A75)
    static let deepTeal = fixed(0x0B5E5A)
    static let code = fixed(0xFF8A3D)
    static let onCode = fixed(0x2A1200)
    static let darkInk = fixed(0x0B1614)

    static func dynamic(_ light: UInt32, _ dark: UInt32) -> Color {
        Color(nsColor: NSColor(name: nil) { $0.bestMatch(from: [.aqua, .darkAqua]) == .darkAqua ? color(dark) : color(light) })
    }

    private static func fixed(_ value: UInt32) -> Color { Color(nsColor: color(value)) }

    private static func color(_ value: UInt32) -> NSColor {
        func part(_ shift: UInt32) -> CGFloat { CGFloat((value >> shift) & 0xFF) / 255 }
        return NSColor(srgbRed: part(16), green: part(8), blue: part(0), alpha: 1)
    }
}

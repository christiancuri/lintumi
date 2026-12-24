import AppKit
import SwiftUI

/// The mark, on its 52 by 48 grid: a speech bubble with an eye, a smile and an orange beak.
enum BirdPart {
    static func body(_ p: inout Path) {
        p.move(to: pt(5, 41))
        p.addCurve(to: pt(12.5, 29), control1: pt(11, 39), control2: pt(13, 35))
        p.addCurve(to: pt(28, 8.5), control1: pt(10, 17), control2: pt(18, 8))
        p.addCurve(to: pt(41, 23), control1: pt(36.5, 9), control2: pt(41, 15.5))
        p.addCurve(to: pt(22, 38.5), control1: pt(41, 33), control2: pt(32.5, 39))
        p.addCurve(to: pt(5, 41), control1: pt(16, 38.2), control2: pt(11, 41))
        p.closeSubpath()
    }

    static func beak(_ p: inout Path) { p.addLines([pt(40, 16.5), pt(49, 21.5), pt(40.8, 26)]); p.closeSubpath() }

    static func eye(_ p: inout Path) { p.addEllipse(in: CGRect(x: 29.7, y: 15.7, width: 4.6, height: 4.6)) }

    static func wing(_ p: inout Path) {
        p.move(to: pt(12.6, 24))
        p.addCurve(to: pt(28.5, 26.2), control1: pt(17.5, 21.2), control2: pt(24, 21.8))
        p.addCurve(to: pt(12.6, 24), control1: pt(25.5, 32.6), control2: pt(15.5, 33))
        p.closeSubpath()
    }

    private static func pt(_ x: CGFloat, _ y: CGFloat) -> CGPoint { CGPoint(x: x, y: y) }
}

struct Bird: View {
    /// The width; the height follows.
    var size: CGFloat

    var body: some View {
        Canvas { context, canvas in
            context.scaleBy(x: canvas.width / 52, y: canvas.height / 48)
            context.fill(Path(BirdPart.body), with: .color(.white))
            context.fill(Path(BirdPart.beak), with: .color(Palette.code))
            context.fill(Path(BirdPart.eye), with: .color(Palette.brand))
            context.fill(Path(BirdPart.wing), with: .color(Color(red: 0x8C / 255, green: 0xCB / 255, blue: 0xC5 / 255)))
        }
        .frame(width: size, height: size * 48 / 52)
        .accessibilityHidden(true)
    }

    /// One color, as the menu bar wants it: macOS paints it for light and dark bars.
    static func menuBarImage() -> NSImage {
        let size = NSSize(width: 20, height: 18.5)
        let image = NSImage(size: size, flipped: true) { _ in
            guard let context = NSGraphicsContext.current?.cgContext else { return false }
            context.scaleBy(x: size.width / 52, y: size.height / 48)
            context.addPath(Path(BirdPart.body).cgPath)
            context.addPath(Path(BirdPart.beak).cgPath)
            context.fillPath()
            context.setBlendMode(.clear)
            context.addPath(Path(BirdPart.eye).cgPath)
            context.addPath(Path(BirdPart.wing).cgPath)
            context.fillPath()
            return true
        }
        image.isTemplate = true
        image.accessibilityDescription = "lintumi"
        return image
    }
}

/// The mark on its teal square.
struct BirdBadge: View {
    var size: CGFloat

    var body: some View {
        Bird(size: size * 0.7)
            .frame(width: size, height: size)
            .background(Palette.brand, in: RoundedRectangle(cornerRadius: size * 0.28, style: .continuous))
    }
}

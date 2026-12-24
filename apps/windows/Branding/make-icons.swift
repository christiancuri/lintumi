// Draws lintumi.ico, the bird of the Mac icon on its teal tile, and the two tray icons: the same bird as a flat shape with
// the eye and the wing cut out, as in the Mac menu bar. tray-dark.ico is white, for a dark taskbar; tray-light.ico is dark,
// for a light one. The shapes are those of apps/web/src/components/bird.tsx.
//
// usage: swift apps/windows/Branding/make-icons.swift [<folder for one PNG per size, to look at>]
import AppKit

let here = URL(fileURLWithPath: #filePath).deletingLastPathComponent()
let previews = CommandLine.arguments.dropFirst().first.map { URL(fileURLWithPath: $0) }

let body = "M5 41C11 39 13 35 12.5 29C10 17 18 8 28 8.5C36.5 9 41 15.5 41 23C41 33 32.5 39 22 38.5C16 38.2 11 41 5 41Z"
let beak = "M40 16.5L49 21.5L40.8 26Z"
let wing = "M12.6 24C17.5 21.2 24 21.8 28.5 26.2C25.5 32.6 15.5 33 12.6 24Z"
/// The eye as a path, so that it can be cut out of the body.
func eye(_ r: Double) -> String { "M\(32 - r) 18a\(r) \(r) 0 1 0 \(2 * r) 0a\(r) \(r) 0 1 0 \(-2 * r) 0Z" }

/// The bird is 44 by 32.5 units around (27, 24.75); `width` is its share of the canvas.
func placed(_ shapes: String, width: Double) -> String {
    let scale = 1024 * width / 44
    return "<g transform=\"translate(\(512 - 27 * scale) \(512 - 24.75 * scale)) scale(\(scale))\">\(shapes)</g>"
}

func canvas(_ content: String) -> Data {
    Data("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1024\" height=\"1024\" viewBox=\"0 0 1024 1024\">\(content)</svg>".utf8)
}

func tile(size: Int) -> Data {
    // Small sizes get a larger bird and eye, and use the whole canvas.
    let small = size <= 32
    let inset = small ? 0.0 : 24.0
    let side = 1024 - 2 * inset
    let bird = """
    <path fill="#fff" d="\(body)"/><path fill="#ff8a3d" d="\(beak)"/>\
    <path fill="#0b7a75" d="\(eye(small ? 2.9 : 2.3))"/><path fill="#8ccbc5" d="\(wing)"/>
    """
    return canvas("""
    <rect x="\(inset)" y="\(inset)" width="\(side)" height="\(side)" rx="\(side * 0.2)" fill="#0b7a75"/>\
    \(placed(bird, width: small ? 0.84 : 0.68))
    """)
}

func tray(size: Int, color: String) -> Data {
    let shape = "<path fill=\"\(color)\" fill-rule=\"evenodd\" d=\"\(body)\(eye(size <= 20 ? 3 : 2.6))\(wing)\"/><path fill=\"\(color)\" d=\"\(beak)\"/>"
    return canvas(placed(shape, width: 1))
}

func render(_ svg: Data, _ size: Int) -> NSBitmapImageRep {
    let bitmap = NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: size, pixelsHigh: size, bitsPerSample: 8, samplesPerPixel: 4,
        hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: size * 4, bitsPerPixel: 32)!
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: bitmap)
    NSGraphicsContext.current!.imageInterpolation = .high
    NSImage(data: svg)!.draw(in: NSRect(x: 0, y: 0, width: size, height: size))
    NSGraphicsContext.restoreGraphicsState()
    return bitmap
}

extension Data {
    mutating func append16(_ value: Int) { Swift.withUnsafeBytes(of: UInt16(value).littleEndian) { append(contentsOf: $0) } }
    mutating func append32(_ value: Int) { Swift.withUnsafeBytes(of: UInt32(value).littleEndian) { append(contentsOf: $0) } }
}

/// The classic 32-bit entry (some Windows shell code reads PNG entries only at 256 px): BGRA rows, bottom up, then an empty mask.
func classicEntry(_ bitmap: NSBitmapImageRep) -> Data {
    let size = bitmap.pixelsWide
    var data = Data()
    data.append32(40)
    data.append32(size)
    data.append32(size * 2)
    data.append16(1)
    data.append16(32)
    for _ in 0 ..< 6 { data.append32(0) }
    let pixels = bitmap.bitmapData!
    for y in stride(from: size - 1, through: 0, by: -1) {
        for x in 0 ..< size {
            let p = pixels + y * bitmap.bytesPerRow + x * 4
            let alpha = Int(p[3])
            // The bitmap is premultiplied and icons are not.
            let straight = { (value: UInt8) in alpha == 0 ? UInt8(0) : UInt8(min(255, (Int(value) * 255 + alpha / 2) / alpha)) }
            data.append(contentsOf: [straight(p[2]), straight(p[1]), straight(p[0]), p[3]])
        }
    }
    data.append(Data(count: (size + 31) / 32 * 4 * size))
    return data
}

func write(_ name: String, sizes: [Int], svg: (Int) -> Data) {
    let images = sizes.map { size in
        let bitmap = render(svg(size), size)
        let png = bitmap.representation(using: .png, properties: [:])!
        if let previews {
            try! FileManager.default.createDirectory(at: previews, withIntermediateDirectories: true)
            try! png.write(to: previews.appendingPathComponent("\(name)-\(size).png"))
        }
        return size == 256 ? png : classicEntry(bitmap)
    }
    var ico = Data()
    ico.append16(0)
    ico.append16(1)
    ico.append16(sizes.count)
    var position = 6 + 16 * sizes.count
    for (size, image) in zip(sizes, images) {
        ico.append(contentsOf: [UInt8(size % 256), UInt8(size % 256), 0, 0])
        ico.append16(1)
        ico.append16(32)
        ico.append32(image.count)
        ico.append32(position)
        position += image.count
    }
    images.forEach { ico.append($0) }
    try! ico.write(to: here.appendingPathComponent("\(name).ico"))
    print("\(name).ico: \(sizes.count) sizes, \(ico.count) bytes")
}

write("lintumi", sizes: [16, 20, 24, 32, 40, 48, 64, 128, 256], svg: tile)
// 16 px at 100% to 48 px at 300%.
write("tray-dark", sizes: [16, 20, 24, 28, 32, 40, 48]) { tray(size: $0, color: "#ffffff") }
write("tray-light", sizes: [16, 20, 24, 28, 32, 40, 48]) { tray(size: $0, color: "#1b1b1b") }

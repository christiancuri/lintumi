import CoreImage.CIFilterBuiltins
import LintumiKit
import SwiftUI

/// The first screen: a code for the phone to scan.
struct LinkView: View {
    let model: AppModel
    @State private var isEditingServer = false
    @State private var server = ""

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: 12) {
                Bird(size: 34)
                Text(verbatim: "lintumi").font(.system(size: 20, weight: .semibold))
            }
            .padding(.top, 24)
            Spacer()
            HStack(spacing: 72) {
                steps.frame(maxWidth: 440, alignment: .leading)
                code
            }
            .frame(maxWidth: .infinity)
            Spacer()
            serverButton
        }
        .font(.system(size: 16))
        .foregroundStyle(.white)
        .padding(EdgeInsets(top: 28, leading: 56, bottom: 28, trailing: 56))
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(Palette.brand)
    }

    private var steps: some View {
        VStack(alignment: .leading, spacing: 16) {
            Text(L("Link this Mac to your phone")).font(.system(size: 44, weight: .bold)).fixedSize(horizontal: false, vertical: true)
            if model.wasUnlinked { Text(L("Your phone unlinked this Mac. Its texts are no longer here.")).fontWeight(.semibold) }
            ForEach(Array([
                L("Open lintumi on your Android phone."), L("Tap the laptop icon, then Link a device."), L("Point the camera at this code."),
            ].enumerated()), id: \.offset) { index, step in
                HStack(alignment: .firstTextBaseline, spacing: 10) {
                    Text(verbatim: "\(index + 1).").monospacedDigit()
                    Text(step)
                }
            }
            HStack(alignment: .firstTextBaseline, spacing: 12) {
                Image(systemName: "lock")
                Text(L("Your phone hands this Mac the key to your texts. Our server only stores them locked."))
            }
            .font(.system(size: 14)).padding(.top, 8)
            if let notice = model.notice { Text(notice).fontWeight(.semibold) }
        }
        .fixedSize(horizontal: false, vertical: true)
    }

    private var code: some View {
        ZStack {
            RoundedRectangle(cornerRadius: 32, style: .continuous).fill(.white)
            switch model.linkState {
            case .preparing: ProgressView().tint(Palette.brand).environment(\.colorScheme, .light)
            case let .code(link):
                QRCode(text: link.text).frame(width: 340, height: 340)
                    .overlay { BirdBadge(size: 54).padding(5).background(.white, in: RoundedRectangle(cornerRadius: 18, style: .continuous)) }
                    .accessibilityElement().accessibilityLabel(L("QR code to link this Mac"))
            case .offline:
                VStack(spacing: 14) {
                    Image(systemName: "wifi.slash").font(.system(size: 30, weight: .light))
                    Text(L("No connection to the server. Trying again.")).multilineTextAlignment(.center)
                }
                .foregroundStyle(Palette.darkInk).padding(40)
            }
        }
        .frame(width: 400, height: 400)
    }

    private var serverButton: some View {
        Button(L("Server: \(model.preferences.server.host() ?? "")")) {
            server = model.preferences.customServer ?? Preferences.defaultServer
            isEditingServer = true
        }
        .buttonStyle(.plain).font(.small).opacity(0.85)
        .popover(isPresented: $isEditingServer) {
            VStack(alignment: .leading, spacing: 10) {
                Text(L("Server address")).font(.system(size: 14, weight: .semibold))
                TextField("", text: $server, prompt: Text(verbatim: Preferences.defaultServer)).frame(width: 280).onSubmit(save)
                Text(L("Only for your own server. It must start with https://")).font(.small).foregroundStyle(Palette.muted)
                Button(L("Save"), action: save).buttonStyle(FilledButton()).disabled(!server.isEmpty && Preferences.serverURL(server) == nil)
            }
            .foregroundStyle(Palette.ink).padding(16)
        }
    }

    private func save() {
        guard server.isEmpty || Preferences.serverURL(server) != nil else { return }
        model.use(server: server.isEmpty || server == Preferences.defaultServer ? nil : server)
        isEditingServer = false
    }
}

struct QRCode: View {
    let text: String

    var body: some View {
        if let image = Self.image(text) { Image(nsImage: image).interpolation(.none).resizable() }
    }

    /// The highest correction level: the mark covers the middle.
    static func image(_ text: String) -> NSImage? {
        let filter = CIFilter.qrCodeGenerator()
        filter.message = Data(text.utf8)
        filter.correctionLevel = "H"
        guard let output = filter.outputImage, let code = CIContext().createCGImage(output, from: output.extent) else { return nil }
        return NSImage(cgImage: code, size: NSSize(width: code.width, height: code.height))
    }
}

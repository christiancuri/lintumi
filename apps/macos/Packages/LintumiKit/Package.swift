// swift-tools-version: 6.2
import PackageDescription

let package = Package(
    name: "LintumiKit",
    platforms: [.macOS(.v26)],
    products: [.library(name: "LintumiKit", targets: ["LintumiKit"])],
    targets: [
        .target(name: "LintumiKit", swiftSettings: [.enableUpcomingFeature("ExistentialAny")]),
        .testTarget(name: "LintumiKitTests", dependencies: ["LintumiKit"], swiftSettings: [.enableUpcomingFeature("ExistentialAny")]),
    ],
    swiftLanguageModes: [.v6]
)

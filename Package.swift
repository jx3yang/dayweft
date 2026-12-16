// swift-tools-version: 5.9
import PackageDescription

var products: [Product] = [
    .library(name: "DayweftCore", targets: ["DayweftCore"]),
    .executable(name: "dayweft-replay", targets: ["ReplayCLI"])
]
var targets: [Target] = [
    .target(name: "DemoSamples", path: "Evals", exclude: ["Expectations"],
            resources: [.copy("Fixtures")]),
    .target(name: "DayweftCore", dependencies: ["DemoSamples"], path: "Sources",
            exclude: ["DayweftApp", "ReplayCLI"]),
    .executableTarget(name: "ReplayCLI", dependencies: ["DayweftCore"]),
    .testTarget(name: "DayweftTests", dependencies: ["DayweftCore"], path: "Tests")
]
#if os(macOS)
products.append(.executable(name: "Dayweft", targets: ["DayweftApp"]))
targets.append(.executableTarget(name: "DayweftApp", dependencies: ["DayweftCore"]))
#endif

let package = Package(name: "Dayweft", platforms: [.macOS(.v13)],
                      products: products, targets: targets)

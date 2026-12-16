import Foundation

/// Only synthetic inputs ship with the demo. Expected answers stay in the test suite.
package enum Samples {
    package static func load(_ name: String) throws -> Data {
        if Bundle.main.bundleIdentifier == "com.jx3yang.dayweft" {
            guard let sample = Bundle.main.url(forResource: name, withExtension: "json",
                                               subdirectory: "Fixtures") else {
                throw CocoaError(.fileNoSuchFile)
            }
            return try Data(contentsOf: sample)
        }
        guard let url = Bundle.module.url(forResource: name, withExtension: "json",
                                          subdirectory: "Fixtures") else {
            throw CocoaError(.fileNoSuchFile)
        }
        return try Data(contentsOf: url)
    }
}

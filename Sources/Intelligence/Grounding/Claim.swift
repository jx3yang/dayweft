import Foundation

/// A proposed observation. Only claims checked against the current replay may be displayed.
public struct Claim: Codable, Equatable, Sendable {
    public let kind: String
    public let project: String
    public let language: String?
    public let count: Int?
    public let evidence: [String]
}

extension Claim {
    public init(from decoder: Decoder) throws {
        let fields = try decoder.container(keyedBy: StrictKey.self)
        kind = try fields.decode(String.self, forKey: "kind")
        project = try fields.decode(String.self, forKey: "project")
        evidence = try fields.decode([String].self, forKey: "evidence")

        let invalid = DecodingError.dataCorrupted(.init(
            codingPath: decoder.codingPath, debugDescription: "Invalid Resume claim"
        ))
        guard evidence.count == 1, validID(evidence[0]), validID(project) else { throw invalid }

        switch kind {
        case "files.changed":
            try fields.require("kind", "project", "evidence", "count", "language")
            let value = try fields.decode(Int.self, forKey: "count")
            let name = try fields.decode(String.self, forKey: "language")
            guard (1...65_535).contains(value), ["swift", "go"].contains(name) else { throw invalid }
            count = value
            language = name
        case "revision.changed":
            try fields.require("kind", "project", "evidence")
            count = nil
            language = nil
        default:
            throw invalid
        }
    }
}

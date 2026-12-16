import Foundation

/// Live activity is deliberately narrower than the synthetic project vocabulary.
public enum ActivityCategory: String, Codable, CaseIterable, Sendable {
    case editor, terminal, idle
}

public struct ActivityRecord: Codable, Identifiable, Equatable, Sendable {
    public let id: UUID
    public let at: Date
    public let category: ActivityCategory

    public init(id: UUID = UUID(), at: Date, category: ActivityCategory) {
        self.id = id
        self.at = at
        self.category = category
    }

    public init(from decoder: Decoder) throws {
        try decoder.container(keyedBy: StrictKey.self).require("id", "at", "category")
        let fields = try decoder.container(keyedBy: CodingKeys.self)
        self.init(id: try fields.decode(UUID.self, forKey: .id),
                  at: try fields.decode(Date.self, forKey: .at),
                  category: try fields.decode(ActivityCategory.self, forKey: .category))
    }
}

import Foundation

public enum Payload: Equatable, Sendable {
    case active(category: String)
    case idle
    case files(project: String, language: String, count: Int)
    case revision(project: String)
}

public struct Event: Identifiable, Equatable, Sendable {
    public let id: String
    public let at: Date
    public let payload: Payload
}

/// Synthetic inputs only. Display text stays outside the evidence vocabulary.
public struct Replay: Decodable, Sendable {
    public let scenario: String
    public let question: String
    public let now: Date
    public let timeZone: TimeZone
    public let localAliases: [String: String]
    public let events: [Event]

    public static func decode(_ data: Data) throws -> Replay {
        guard data.count <= 2_000_000 else { throw ReplayError.invalidInput }
        do {
            return try JSONDecoder().decode(Self.self, from: data)
        } catch {
            // A Foundation decoder error can contain input bytes or untrusted keys.
            throw ReplayError.invalidInput
        }
    }

    public init(from decoder: Decoder) throws {
        do {
            let root = try decoder.container(keyedBy: StrictKey.self)
            try root.require("scenario", "question", "now", "time_zone", "local_aliases", "events")
            scenario = try root.identifier("scenario")
            question = try root.text("question")
            let zoneID = try root.text("time_zone")
            guard validDisplayText(question, limit: 256),
                  let zone = TimeZone(identifier: zoneID) else { throw ReplayError.invalidInput }
            timeZone = zone
            localAliases = try root.decode([String: String].self, forKey: "local_aliases")
            guard localAliases.allSatisfy({ validID($0.key) && validDisplayText($0.value, limit: 80) })
            else { throw ReplayError.invalidInput }

            let clock = ISO8601DateFormatter()
            clock.timeZone = TimeZone(secondsFromGMT: 0)
            now = try root.timestamp("now", clock: clock)

            var array = try root.nestedUnkeyedContainer(forKey: "events")
            var ids = Set<String>()
            var decoded: [Event] = []
            while !array.isAtEnd {
                let object = try array.nestedContainer(keyedBy: StrictKey.self)
                let event = try object.event(clock: clock)
                guard ids.insert(event.id).inserted else { throw ReplayError.invalidInput }
                decoded.append(event)
            }
            events = decoded
        } catch {
            throw ReplayError.invalidInput
        }
    }
}

private enum ReplayError: Error { case invalidInput }

func validID(_ value: String) -> Bool {
    (1...64).contains(value.utf8.count) && value.utf8.allSatisfy {
        switch $0 {
        case 48...57, 65...90, 97...122, 45, 95: return true
        default: return false
        }
    }
}

private func validDisplayText(_ value: String, limit: Int) -> Bool {
    !value.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty
        && value.count <= limit
        && value.rangeOfCharacter(from: .controlCharacters) == nil
}

// A fixed CodingKeys enum would silently hide unknown keys from allKeys.
struct StrictKey: CodingKey, ExpressibleByStringLiteral {
    let stringValue: String
    var intValue: Int? { nil }
    init(stringValue: String) { self.stringValue = stringValue }
    init(stringLiteral value: String) { self.init(stringValue: value) }
    init?(intValue: Int) { return nil }
}

extension KeyedDecodingContainer where Key == StrictKey {
    func require(_ names: String...) throws {
        guard Set(allKeys.map(\.stringValue)) == Set(names) else { throw ReplayError.invalidInput }
    }
}

private extension KeyedDecodingContainer where Key == StrictKey {
    func text(_ key: StrictKey) throws -> String {
        try decode(String.self, forKey: key)
    }

    func identifier(_ key: StrictKey) throws -> String {
        let value = try text(key)
        guard validID(value) else { throw ReplayError.invalidInput }
        return value
    }

    func timestamp(_ key: StrictKey, clock: ISO8601DateFormatter) throws -> Date {
        let raw = try text(key)
        guard let date = clock.date(from: raw), clock.string(from: date) == raw
        else { throw ReplayError.invalidInput }
        return date
    }

    func event(clock: ISO8601DateFormatter) throws -> Event {
        try require("id", "version", "at", "source", "kind", "payload")
        guard try decode(Int.self, forKey: "version") == 1 else { throw ReplayError.invalidInput }
        let object = try nestedContainer(keyedBy: StrictKey.self, forKey: "payload")
        let payload: Payload
        switch (try text("source"), try text("kind")) {
        case ("system", "app.active"):
            try object.require("category")
            let category = try object.text("category")
            guard ["editor", "terminal", "browser"].contains(category)
            else { throw ReplayError.invalidInput }
            payload = .active(category: category)
        case ("system", "system.idle"):
            try object.require()
            payload = .idle
        case ("projects", "files.changed"):
            try object.require("project", "language", "count")
            let count = try object.decode(Int.self, forKey: "count")
            let language = try object.text("language")
            guard (1...65_535).contains(count), ["swift", "go"].contains(language)
            else { throw ReplayError.invalidInput }
            payload = .files(project: try object.identifier("project"), language: language, count: count)
        case ("git", "revision.changed"):
            try object.require("project")
            payload = .revision(project: try object.identifier("project"))
        default:
            throw ReplayError.invalidInput
        }
        return Event(id: try identifier("id"), at: try timestamp("at", clock: clock), payload: payload)
    }
}

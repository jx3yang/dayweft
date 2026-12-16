import DemoSamples
import Foundation

public enum DemoScenario: String, CaseIterable {
    case resume, switching
}

public struct DisplayRow: Identifiable {
    public let id: String
    public let project: String?
    public let time: String
    public let text: String
    public let symbol: String
}

/// A reversible demo. The original bundled sample is immutable.
public struct DemoSession {
    private let replay: Replay
    private var hidden: Set<String> = []
    public var hiddenCount: Int { hidden.count }
    public let day: String
    public private(set) var projectName: String?
    public private(set) var facts: [DisplayRow] = []
    public private(set) var timeline: [DisplayRow] = []

    public let scenario: DemoScenario

    public init(_ scenario: DemoScenario = .resume) throws {
        self.scenario = scenario
        let replay = try Replay.decode(Samples.load(scenario.rawValue))
        self.replay = replay
        var calendar = Calendar(identifier: .gregorian)
        calendar.timeZone = replay.timeZone
        guard let yesterday = calendar.date(byAdding: .day, value: -1, to: replay.now) else {
            throw CocoaError(.fileReadCorruptFile)
        }
        day = Self.formatter("EEEE, MMMM d, yyyy", replay.timeZone).string(from: yesterday)
        refresh()
    }

    public mutating func forget(_ id: String) {
        guard timeline.contains(where: { $0.id == id }) else { return }
        hidden.insert(id)
        refresh()
    }

    public mutating func reset() {
        hidden.removeAll()
        refresh()
    }

    private static func formatter(_ pattern: String, _ zone: TimeZone) -> DateFormatter {
        let formatter = DateFormatter()
        formatter.locale = Locale(identifier: "en_US_POSIX")
        formatter.timeZone = zone
        formatter.dateFormat = pattern
        return formatter
    }

    private mutating func refresh() {
        let answer = ResumeEngine.answer(for: replay, excluding: hidden)
        let clock = Self.formatter("h:mm a", replay.timeZone)
        let aliases = replay.localAliases
        projectName = answer.project.map { aliases[$0] ?? "Unnamed project" }
        let cited = Set(answer.claims.flatMap(\.evidence))
        timeline = answer.events.map { event in
            let label: String
            let symbol: String
            var alias: String?
            switch event.payload {
            case .active(let category):
                label = "\(category.capitalized) came into focus"
                symbol = category == "terminal" ? "terminal" : "macwindow"
            case .idle:
                label = "Idle period began"
                symbol = "pause.circle"
            case .files(let project, let language, let count):
                let noun = count == 1 ? "file" : "files"
                alias = aliases[project] ?? "Unnamed project"
                label = "\(count) \(language.capitalized) \(noun) changed"
                symbol = "doc.on.doc"
            case .revision(let project):
                alias = aliases[project] ?? "Unnamed project"
                label = "Checked-out revision changed"
                symbol = "arrow.triangle.branch"
            }
            return DisplayRow(id: event.id, project: alias, time: clock.string(from: event.at),
                              text: label, symbol: symbol)
        }
        facts = timeline.filter { cited.contains($0.id) }
    }
}

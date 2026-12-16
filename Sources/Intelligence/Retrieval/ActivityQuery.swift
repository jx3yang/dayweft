import Foundation

/// A local model may choose a filter. It never supplies the answer or sees the rows.
public enum ActivityQuery: String, CaseIterable, Sendable {
    case latest, today, yesterday, lastEditor, lastTerminal

    public var title: String {
        switch self {
        case .latest: return "Last activity"
        case .today: return "Starts today"
        case .yesterday: return "Starts yesterday"
        case .lastEditor: return "Last editor start"
        case .lastTerminal: return "Last terminal start"
        }
    }

    public func evidence(in records: [ActivityRecord], now: Date, calendar: Calendar) -> [ActivityRecord] {
        let start = calendar.startOfDay(for: now)
        let previous = calendar.startOfDay(for: start.addingTimeInterval(-1))
        return records.filter { record in
            guard record.category != .idle, record.at <= now else { return false }
            switch self {
            case .today: return record.at >= start
            case .yesterday: return record.at >= previous && record.at < start
            case .lastEditor: return record.category == .editor
            case .lastTerminal: return record.category == .terminal
            case .latest: return true
            }
        }.sorted { $0.at > $1.at }
    }
}

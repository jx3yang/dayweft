import Foundation

/// Only summarize recorded starts. Missing end markers never imply elapsed work.
public struct ActivityRecap {
    public let summary: String
    public let evidence: [UUID]

    public init(records: [ActivityRecord], now: Date, calendar: Calendar) {
        let starts = records.filter { $0.at <= now && $0.category != .idle }
        guard let last = starts.last else {
            summary = "No recorded app activity."
            evidence = []
            return
        }
        let today = starts.filter { calendar.isDate($0.at, inSameDayAs: now) }
        let date = DateFormatter()
        date.calendar = calendar
        date.timeZone = calendar.timeZone
        date.dateStyle = .short
        date.timeStyle = .short
        let label = last.category == .editor ? "Editor" : "Terminal"
        let count = today.count
        let noun = count == 1 ? "interval" : "intervals"
        summary = "Last recorded start · \(label), \(date.string(from: last.at)). \(count) \(noun) started today."
        evidence = today.isEmpty ? [last.id] : today.map(\.id)
    }
}

import Foundation

struct ResumeEvidence {
    let timeline: [Event]
    let project: String?
    let observations: [Event]

    init(replay: Replay, excluding: Set<String>) {
        var calendar = Calendar(identifier: .gregorian)
        calendar.timeZone = replay.timeZone
        let today = calendar.startOfDay(for: replay.now)
        // Resolve the preceding local day even on a 23- or 25-hour DST transition.
        let yesterday = calendar.startOfDay(for: today.addingTimeInterval(-1))
        let events = replay.events
            .filter { yesterday <= $0.at && $0.at < today && !excluding.contains($0.id) }
            .sorted { ($0.at, $0.id) < ($1.at, $1.id) }
        timeline = events

        // An event ID can stabilize display order, but cannot break a tie for recency.
        let candidates = events.filter { $0.payload.resumeProject != nil }
        guard let latest = candidates.last,
              let selected = latest.payload.resumeProject,
              !candidates.contains(where: { $0.at == latest.at && $0.payload.resumeProject != selected })
        else {
            project = nil
            observations = []
            return
        }
        project = selected
        // Limit model input after filtering. The full timeline stays inspectable.
        observations = Array(candidates.filter { $0.payload.resumeProject == selected }.suffix(64))
    }
}

private extension Payload {
    var resumeProject: String? {
        switch self {
        case .files(let project, _, _), .revision(let project): return project
        case .active, .idle: return nil
        }
    }
}

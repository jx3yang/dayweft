public struct ResumeAnswer: Sendable {
    public let events: [Event]
    public let project: String?
    public let claims: [Claim]
    public let unknown: [String]
}

public enum ResumeEngine {
    public static func answer(
        for replay: Replay,
        excluding: Set<String> = [],
        model: any ResumeModel = FixtureResumeModel()
    ) -> ResumeAnswer {
        let scope = ResumeEvidence(replay: replay, excluding: excluding)
        var claims: [Claim] = []
        if !scope.observations.isEmpty,
           let proposed = try? model.propose(from: scope.observations),
           proposed.count == scope.observations.count,
           zip(proposed, scope.observations).allSatisfy({ supports($0.0, with: $0.1) }) {
            // Enforce chronological, one-to-one coverage. On failure retain only the timeline.
            claims = proposed
        }
        // This vocabulary contains no test results. A model cannot override that uncertainty.
        let unknown = scope.project == nil ? ["project", "test_outcome"] : ["test_outcome"]
        return ResumeAnswer(events: scope.timeline, project: scope.project, claims: claims, unknown: unknown)
    }

    public static func accepts(_ claim: Claim, for replay: Replay, excluding: Set<String> = []) -> Bool {
        let scope = ResumeEvidence(replay: replay, excluding: excluding)
        return scope.observations.contains { supports(claim, with: $0) }
    }

    private static func supports(_ claim: Claim, with event: Event) -> Bool {
        guard claim.evidence == [event.id] else { return false }
        switch event.payload {
        case let .files(project, language, count):
            return claim.kind == "files.changed" && claim.project == project
                && claim.language == language && claim.count == count
        case let .revision(project):
            return claim.kind == "revision.changed" && claim.project == project
                && claim.language == nil && claim.count == nil
        case .active, .idle:
            return false
        }
    }
}

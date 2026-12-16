/// The model sees only eligible project observations. Display aliases stay with the app.
public protocol ResumeModel {
    func propose(from observations: [Event]) throws -> [Claim]
}

/// Offline stand-in for a local model. No generated prose reaches the UI.
public struct FixtureResumeModel: ResumeModel {
    public init() {}

    public func propose(from observations: [Event]) -> [Claim] {
        observations.compactMap { observation in
            switch observation.payload {
            case let .files(project, language, count):
                return Claim(kind: "files.changed", project: project, language: language,
                             count: count, evidence: [observation.id])
            case let .revision(project):
                return Claim(kind: "revision.changed", project: project, language: nil,
                             count: nil, evidence: [observation.id])
            case .active, .idle:
                return nil
            }
        }
    }
}

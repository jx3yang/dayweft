import Foundation
import XCTest
@testable import DayweftCore

final class ResumeEngineTests: XCTestCase {
    private func replay(_ rows: [String], now: String = "2026-12-16T14:00:00Z") throws -> Replay {
        let input = """
        {"scenario":"resume","question":"Where did I leave off yesterday?",
         "now":"\(now)","time_zone":"America/New_York",
         "local_aliases":{"p1":"Atlas","p2":"Orbit"},"events":[\(rows.joined(separator: ","))]}
        """
        return try Replay.decode(Data(input.utf8))
    }

    private func revision(_ id: String, _ time: String, _ project: String = "p1") -> String {
        """
        {"id":"\(id)","version":1,"at":"\(time)","source":"git",
         "kind":"revision.changed","payload":{"project":"\(project)"}}
        """
    }

    func testDayBoundariesSurviveBothDSTTransitions() throws {
        // New York spring day is 23 hours, autumn day is 25 hours.
        for (now, before, start, end, after) in [
            ("2026-03-09T14:00:00Z", "2026-03-08T04:59:59Z", "2026-03-08T05:00:00Z",
             "2026-03-09T03:59:59Z", "2026-03-09T04:00:00Z"),
            ("2026-11-02T14:00:00Z", "2026-11-01T03:59:59Z", "2026-11-01T04:00:00Z",
             "2026-11-02T04:59:59Z", "2026-11-02T05:00:00Z")
        ] {
            let input = try replay([revision("e3", end), revision("e1", before),
                                    revision("e2", start), revision("e4", after)], now: now)
            let answer = ResumeEngine.answer(for: input)
            XCTAssertEqual(answer.events.map(\.id), ["e2", "e3"])
            XCTAssertEqual(answer.claims.flatMap(\.evidence), ["e2", "e3"])
        }
    }

    func testRemovingLatestEvidenceRecomputesProjectAndInvalidatesStaleClaims() throws {
        let input = try replay([
            revision("e1", "2026-12-15T10:00:00Z"),
            revision("e2", "2026-12-15T11:00:00Z", "p2"),
            revision("e3", "2026-12-15T12:00:00Z")
        ])
        let original = ResumeEngine.answer(for: input)
        XCTAssertEqual(original.claims.flatMap(\.evidence), ["e1", "e3"])
        let revised = ResumeEngine.answer(for: input, excluding: ["e3"])
        XCTAssertEqual(revised.project, "p2")
        XCTAssertEqual(revised.events.map(\.id), ["e1", "e2"])
        XCTAssertEqual(revised.claims.flatMap(\.evidence), ["e2"])
        for claim in original.claims {
            XCTAssertFalse(ResumeEngine.accepts(claim, for: input, excluding: ["e3"]))
        }
        XCTAssertFalse(ResumeEngine.accepts(try XCTUnwrap(revised.claims.first), for: input))
        let empty = ResumeEngine.answer(for: input, excluding: ["e1", "e2", "e3"])
        XCTAssertTrue(empty.events.isEmpty)
        XCTAssertTrue(empty.claims.isEmpty)
        XCTAssertTrue(empty.unknown.contains("project"))
    }

    func testConflictingProjectsAtSameInstantRemainUnknown() throws {
        let input = try replay([
            revision("e2", "2026-12-15T11:00:00Z", "p2"),
            revision("e1", "2026-12-15T11:00:00Z")
        ])
        let answer = ResumeEngine.answer(for: input)
        XCTAssertEqual(answer.events.map(\.id), ["e1", "e2"])
        XCTAssertNil(answer.project)
        XCTAssertTrue(answer.claims.isEmpty)
        XCTAssertTrue(answer.unknown.contains("project"))
    }

    func testModelFailureOrInconsistentCoverageKeepsOnlyTimeline() throws {
        let input = try replay([
            revision("e1", "2026-12-15T10:00:00Z"),
            revision("e2", "2026-12-15T11:00:00Z")
        ])
        let accepted = ResumeEngine.answer(for: input).claims
        let first = try XCTUnwrap(accepted.first)
        let last = try XCTUnwrap(accepted.last)
        let wrong = Claim(kind: "revision.changed", project: "p2", language: nil,
                          count: nil, evidence: first.evidence)
        let proposals: [[Claim]?] = [
            nil, [first], [first, first], Array(accepted.reversed()), [wrong, last]
        ]
        for proposal in proposals {
            let answer = ResumeEngine.answer(for: input, model: StubModel(output: proposal))
            XCTAssertTrue(answer.claims.isEmpty)
            XCTAssertEqual(answer.events, input.events)
            XCTAssertTrue(answer.unknown.contains("test_outcome"))
        }
    }

    func testStrictClaimDecoding() throws {
        let valid = #"{"kind":"revision.changed","project":"p1","evidence":["e1"]}"#
        let decoder = JSONDecoder()
        let claim = try decoder.decode(Claim.self, from: Data(valid.utf8))
        XCTAssertEqual(try decoder.decode(Claim.self, from: JSONEncoder().encode(claim)), claim)
        for invalid in [
            valid.replacingOccurrences(of: "revision.changed", with: "commit.created"),
            valid.replacingOccurrences(of: #"["e1"]"#, with: #"["e1","e2"]"#),
            valid.replacingOccurrences(of: "}", with: #","count":null}"#),
            valid.replacingOccurrences(of: "}", with: #","note":"synthetic-secret"}"#)
        ] {
            XCTAssertThrowsError(try decoder.decode(Claim.self, from: Data(invalid.utf8)))
        }
    }

    func testCitationRequiresMatchingKindProjectLanguageCountAndID() throws {
        let input = try replay([
            """
            {"id":"e1","version":1,"at":"2026-12-15T10:00:00Z","source":"projects",
             "kind":"files.changed","payload":{"project":"p1","language":"go","count":3}}
            """,
            revision("e2", "2026-12-15T11:00:00Z")
        ])
        func files(_ project: String = "p1", language: String = "go",
                   count: Int = 3, id: String = "e1") -> Claim {
            Claim(kind: "files.changed", project: project, language: language,
                  count: count, evidence: [id])
        }
        XCTAssertTrue(ResumeEngine.accepts(files(), for: input))
        for claim in [files("p2"), files(language: "swift"), files(count: 2),
                      files(id: "e2"), files(id: "absent")] {
            XCTAssertFalse(ResumeEngine.accepts(claim, for: input))
        }
    }

    func testModelInputIsBoundedWithoutTruncatingTimeline() throws {
        let input = try replay((0..<70).map {
            revision(String(format: "e%02d", $0), "2026-12-15T10:00:00Z")
        })
        let answer = ResumeEngine.answer(for: input)
        XCTAssertEqual(answer.events.count, 70)
        XCTAssertEqual(answer.claims.count, 64)
        XCTAssertEqual(answer.claims.first?.evidence, ["e06"])
    }
}

private struct StubModel: ResumeModel {
    enum Failure: Error { case unavailable }
    let output: [Claim]?

    func propose(from observations: [Event]) throws -> [Claim] {
        guard let output else { throw Failure.unavailable }
        return output
    }
}

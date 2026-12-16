import DayweftCore
import Foundation
import XCTest

final class ReplayIntegrationTests: XCTestCase {
    func testResumeEvaluation() throws {
        for scenario in DemoScenario.allCases {
            try check(scenario.rawValue)
        }
    }

    private func check(_ scenario: String) throws {
        struct Expected: Decodable {
            let scenario: String
            let claims: [Claim]
            let unknown: [String]
        }
        let evals = URL(fileURLWithPath: #filePath)
            .deletingLastPathComponent().deletingLastPathComponent().deletingLastPathComponent()
            .appendingPathComponent("Evals")
        let replay = try Replay.decode(Data(contentsOf: evals.appendingPathComponent("Fixtures/\(scenario).json")))
        let data = try Data(contentsOf: evals.appendingPathComponent("Expectations/\(scenario).json"))
        let expected = try JSONDecoder().decode(Expected.self, from: data)
        let answer = ResumeEngine.answer(for: replay)
        XCTAssertEqual(replay.scenario, expected.scenario)
        XCTAssertEqual(answer.claims, expected.claims)
        XCTAssertEqual(answer.unknown, expected.unknown)
        for claim in expected.claims {
            XCTAssertTrue(ResumeEngine.accepts(claim, for: replay))
        }
        let raw = try XCTUnwrap(JSONSerialization.jsonObject(with: data) as? [String: Any])
        let rejected = try XCTUnwrap(raw["reject"] as? [[String: Any]])
        XCTAssertFalse(rejected.isEmpty)
        for object in rejected {
            let encoded = try JSONSerialization.data(withJSONObject: object)
            if let claim = try? JSONDecoder().decode(Claim.self, from: encoded) {
                XCTAssertFalse(ResumeEngine.accepts(claim, for: replay))
            }
        }
    }

    func testSwitchingIgnoresMidnightAndRecomputesAfterRemoval() throws {
        var demo = try DemoSession(.switching)
        XCTAssertEqual(demo.projectName, "Orbit")
        XCTAssertEqual(demo.facts.map(\.time), ["11:58 PM"])
        XCTAssertFalse(demo.timeline.contains { $0.id == "e6" })
        demo.forget("e4")
        XCTAssertEqual(demo.projectName, "Atlas")
        XCTAssertEqual(demo.facts.map(\.id), ["e2", "e3"])
    }

    func testDisplayAndReversibleRemoval() throws {
        var demo = try DemoSession()
        XCTAssertEqual(demo.day, "Tuesday, December 15, 2026")
        XCTAssertEqual(demo.projectName, "Atlas")
        XCTAssertEqual(demo.timeline.map(\.id), ["e1", "e2", "e3", "e4", "e5"])
        XCTAssertEqual(demo.facts.map(\.id), ["e2", "e4"])
        XCTAssertEqual(demo.facts.map(\.time), ["4:15 PM", "4:18 PM"])
        demo.forget("e4")
        demo.forget("e4")
        XCTAssertEqual(demo.hiddenCount, 1)
        XCTAssertEqual(demo.facts.map(\.id), ["e2"])
        XCTAssertFalse(demo.timeline.contains { $0.id == "e4" })
        demo.forget("e2")
        XCTAssertNil(demo.projectName)
        XCTAssertTrue(demo.facts.isEmpty)
        XCTAssertEqual(demo.timeline.count, 3)
        demo.reset()
        XCTAssertEqual(demo.hiddenCount, 0)
        XCTAssertEqual(demo.projectName, "Atlas")
        XCTAssertEqual(demo.facts.count, 2)
    }
}

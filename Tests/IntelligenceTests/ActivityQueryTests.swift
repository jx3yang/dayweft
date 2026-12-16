import XCTest
import DayweftCore

final class ActivityQueryTests: XCTestCase {
    func testOnlySelectedLocalStartsReachRecall() throws {
        var cal = Calendar(identifier: .gregorian)
        cal.timeZone = try XCTUnwrap(TimeZone(identifier: "America/New_York"))
        let now = try XCTUnwrap(ISO8601DateFormatter().date(from: "2026-03-09T04:15:00Z"))
        func row(_ offset: Double, _ category: ActivityCategory) -> ActivityRecord {
            ActivityRecord(at: now.addingTimeInterval(offset), category: category)
        }
        let early = row(-86400, .editor)
        let previous = row(-901, .terminal)
        let today = row(-900, .editor)
        let rows = [today, row(20, .terminal), early, previous, row(-1, .idle)]
        func match(_ query: ActivityQuery) -> [ActivityRecord] {
            query.evidence(in: rows, now: now, calendar: cal)
        }
        XCTAssertEqual(match(.latest), [today, previous, early])
        XCTAssertEqual(match(.lastEditor), [today, early])
        XCTAssertEqual(match(.lastTerminal), [previous])
        XCTAssertEqual(match(.today), [today])
        XCTAssertEqual(match(.yesterday), [previous])
    }

    func testRejectsUnknownModelLabels() {
        for text in ["commit", "tests passed", "today\nlastTerminal", "unknown", ""] {
            XCTAssertNil(ActivityQuery(rawValue: text))
        }
    }
}

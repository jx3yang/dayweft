import Foundation
import XCTest
import DayweftCore

final class ReplayDecodingTests: XCTestCase {
    private let sample = """
    {
      "scenario":"check",
      "question":"Where did I leave off yesterday?",
      "now":"2026-12-16T14:00:00Z",
      "time_zone":"America/New_York",
      "local_aliases":{"p1":"Atlas"},
      "events":[
        {"id":"e1","version":1,"at":"2026-12-15T20:00:00Z","source":"system","kind":"app.active","payload":{"category":"editor"}},
        {"id":"e2","version":1,"at":"2026-12-15T20:01:00Z","source":"projects","kind":"files.changed","payload":{"project":"p1","language":"go","count":2}},
        {"id":"e3","version":1,"at":"2026-12-15T20:02:00Z","source":"git","kind":"revision.changed","payload":{"project":"p1"}},
        {"id":"e4","version":1,"at":"2026-12-15T20:03:00Z","source":"system","kind":"system.idle","payload":{}}
      ]
    }
    """

    func testApprovedShapes() throws {
        let input = try Replay.decode(Data(sample.utf8))
        XCTAssertEqual(input.timeZone.identifier, "America/New_York")
        XCTAssertEqual(input.localAliases, ["p1": "Atlas"])
        XCTAssertEqual(input.events.map(\.payload), [
            .active(category: "editor"), .files(project: "p1", language: "go", count: 2),
            .revision(project: "p1"), .idle
        ])
    }

    func testRejectsUntrustedFieldsWithoutReflectingSecrets() {
        for key in ["scenario", "source", "category", "language", "count", "project"] {
            reject("\"\(key)\":", "\"title\":\"FAKE_SECRET\",\"\(key)\":")
        }
        reject("{}", #"{"url":"FAKE_SECRET"}"#)
        reject(#""editor""#, #""FAKE_SECRET""#)
        reject(#""count":2"#, #""count":"FAKE_SECRET""#)
        reject(#""go""#, #""FAKE_SECRET""#)
        reject(#""git""#, #""FAKE_SECRET""#)
        reject(#""Atlas""#, #""FAKE_SECRET\n""#)
    }

    func testRejectsInvalidIdentityAndSource() {
        reject(#""e3""#, #""e2""#)
        reject(#""e1""#, "\"\"")
        reject("p1", "/tmp/private/path")
        reject("e1", String(repeating: "z", count: 65))
        reject(#""version":1"#, #""version":2"#)
        reject(#""version":1,"#, "")
        reject(#""git""#, #""system""#)
        reject("revision.changed", "commit.created")
    }

    func testRejectsInvalidCountsAndTime() {
        for invalid in ["-1", "0", "1.5", "null", "true", "65536", #""3""#] {
            reject(#""count":2"#, "\"count\":\(invalid)")
        }
        reject("America/New_York", "Invalid/Time_Zone")
        reject("2026-12-15", "2026-02-31")
        reject("14:00:00Z", "14:00:00")
        reject("00:00Z", "00:00Z FAKE_SECRET")
    }

    func testRejectsOversizeData() {
        XCTAssertThrowsError(try Replay.decode(Data(repeating: 32, count: 2_000_001) + Data(sample.utf8)))
    }

    private func reject(_ fragment: String, _ replacement: String,
                        file: StaticString = #filePath, line: UInt = #line) {
        let modified = sample.replacingOccurrences(of: fragment, with: replacement)
        XCTAssertNotEqual(sample, modified, file: file, line: line)
        XCTAssertThrowsError(try Replay.decode(Data(modified.utf8)), file: file, line: line) { error in
            XCTAssertFalse(String(reflecting: error).contains("FAKE_SECRET"), file: file, line: line)
        }
    }
}

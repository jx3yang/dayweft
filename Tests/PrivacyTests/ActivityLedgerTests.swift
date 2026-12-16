import XCTest
import DayweftCore

private final class MemoryStore: ActivityStore {
    var rows: [ActivityRecord] = []
    var locked = false
    func load() throws -> [ActivityRecord] { rows }
    func save(_ records: [ActivityRecord]) throws {
        if locked { throw CocoaError(.fileWriteNoPermission) }
        rows = records
    }
}

final class ActivityLedgerTests: XCTestCase {
    let now = Date(timeIntervalSince1970: 1_797_400_800)

    func testConsentPauseAndStaleCallbacks() throws {
        let store = MemoryStore()
        let ledger = ActivityLedger(store: store)
        XCTAssertFalse(ledger.recording)
        XCTAssertThrowsError(try ledger.start(enabled: [], now: now))
        XCTAssertThrowsError(try ledger.start(enabled: [.idle], now: now))
        let old = try ledger.start(enabled: [.editor], now: now)
        try ledger.receive(.terminal, token: old, now: now)
        XCTAssertTrue(store.rows.isEmpty)
        try ledger.receive(.editor, token: old, now: now)
        try ledger.receive(.editor, token: old, now: now)
        try ledger.pause(now: now)
        let new = try ledger.start(enabled: [.terminal], now: now)
        try ledger.receive(.terminal, token: old, now: now)
        XCTAssertEqual(store.rows.map(\.category), [.editor, .idle])
        try ledger.receive(.terminal, token: new, now: now)
        XCTAssertEqual(store.rows.map(\.category), [.editor, .idle, .terminal])
        XCTAssertFalse(ActivityLedger(store: store).recording)
    }

    func testForgetRecomputesRecapAndSurvivesRelaunch() throws {
        let store = MemoryStore()
        let ledger = ActivityLedger(store: store)
        let token = try ledger.start(enabled: [.editor, .terminal], now: now)
        try ledger.receive(.editor, token: token, now: now)
        let later = now.addingTimeInterval(1000)
        try ledger.receive(.terminal, token: token, now: later)
        let first = try XCTUnwrap(ledger.records.first)
        try ledger.forget(since: later.addingTimeInterval(-900), now: later)
        try ledger.receive(.terminal, token: token, now: later)
        let relaunched = ActivityLedger(store: store)
        try relaunched.load(now: later)
        XCTAssertEqual(relaunched.records, [first])
        let recap = ActivityRecap(records: relaunched.records, now: later, calendar: .current)
        XCTAssertEqual(recap.evidence, [first.id])
        XCTAssertFalse(recap.summary.contains("Terminal"))
        try relaunched.forget(since: .distantPast, now: later)
        XCTAssertTrue(store.rows.isEmpty)
    }

    func testFailedWriteRevokesConsent() throws {
        let store = MemoryStore()
        let ledger = ActivityLedger(store: store)
        let token = try ledger.start(enabled: [.editor], now: now)
        store.locked = true
        XCTAssertThrowsError(try ledger.receive(.editor, token: token, now: now))
        XCTAssertFalse(ledger.recording)
        store.locked = false
        try ledger.receive(.editor, token: token, now: now)
        XCTAssertTrue(store.rows.isEmpty)
    }

    func testRetentionAndClockRollback() throws {
        let store = MemoryStore()
        let ledger = ActivityLedger(store: store)
        store.rows = [ActivityRecord(at: now.addingTimeInterval(-ActivityLedger.retention), category: .editor)]
        let token = try ledger.start(enabled: [.editor], now: now)
        XCTAssertTrue(store.rows.isEmpty)
        try ledger.receive(.editor, token: token, now: now)
        XCTAssertThrowsError(try ledger.receive(.idle, token: token, now: now.addingTimeInterval(-1)))
        XCTAssertFalse(ledger.recording)
    }

    func testLiveRecordsRejectExtraText() throws {
        let value = ActivityRecord(at: now, category: .editor)
        let data = try JSONEncoder().encode(value)
        XCTAssertEqual(try JSONDecoder().decode(ActivityRecord.self, from: data), value)
        var object = try XCTUnwrap(JSONSerialization.jsonObject(with: data) as? [String: Any])
        object["title"] = "synthetic-secret"
        let bad = try JSONSerialization.data(withJSONObject: object)
        XCTAssertThrowsError(try JSONDecoder().decode(ActivityRecord.self, from: bad))
    }
}

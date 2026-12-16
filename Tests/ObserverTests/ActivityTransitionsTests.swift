import XCTest
@testable import DayweftCore

final class ActivityTransitionsTests: XCTestCase {
    func testExactAllowlistAndCategoryDeduplication() {
        var state = ActivityTransitions()
        let id = state.begin()
        for blocked in ["com.google.Chrome", "com.apple.Terminal.fake", "com.apple.terminal", "FAKE_SECRET"] {
            XCTAssertEqual(state.sample(bundleID: blocked, idleSeconds: 0, during: id), [])
        }
        XCTAssertEqual(state.sample(bundleID: "com.apple.dt.Xcode", idleSeconds: 0, during: id), [.editor])
        XCTAssertEqual(state.sample(bundleID: "com.microsoft.VSCode", idleSeconds: 0, during: id), [])
        XCTAssertEqual(state.sample(bundleID: "com.apple.Terminal", idleSeconds: 0, during: id), [.idle, .terminal])
        XCTAssertEqual(state.sample(bundleID: "com.googlecode.iterm2", idleSeconds: 0, during: id), [])
        XCTAssertEqual(state.sample(bundleID: "com.google.Chrome", idleSeconds: 0, during: id), [.idle])
        XCTAssertEqual(state.sample(bundleID: nil, idleSeconds: 0, during: id), [])
    }

    func testInactivityAndInvalidSamplesEndAnIntervalOnlyOnce() {
        var state = ActivityTransitions()
        let id = state.begin()
        for seconds in [300.0, -1, .nan, .infinity] {
            let app = "com.apple.Terminal"
            XCTAssertEqual(state.sample(bundleID: app, idleSeconds: 299, during: id), [.terminal])
            XCTAssertEqual(state.sample(bundleID: app, idleSeconds: seconds, during: id), [.idle])
            XCTAssertEqual(state.sample(bundleID: app, idleSeconds: seconds, during: id), [])
        }
    }

    func testOverlappingInterruptionsRequireAllClearAndFreshFocus() {
        var state = ActivityTransitions()
        let id = state.begin()
        let app = "com.microsoft.VSCode"
        XCTAssertEqual(state.sample(bundleID: app, idleSeconds: 0, during: id), [.editor])
        XCTAssertEqual(state.interrupt(.display, during: id), .idle)
        XCTAssertNil(state.interrupt(.session, during: id))
        XCTAssertNil(state.interrupt(.sleep, during: id))
        state.resume(.display, during: id)
        state.resume(.sleep, during: id)
        XCTAssertFalse(state.canSample(id))
        XCTAssertEqual(state.sample(bundleID: app, idleSeconds: 0, during: id), [])
        state.resume(.session, during: id)
        XCTAssertEqual(state.sample(bundleID: nil, idleSeconds: 0, during: id), [])
        XCTAssertEqual(state.sample(bundleID: app, idleSeconds: 0, during: id), [.editor])
    }

    func testStopInvalidatesPendingSamplesAndBoundaries() {
        var state = ActivityTransitions()
        let old = state.begin()
        state.end()
        XCTAssertFalse(state.canSample(old))
        let current = state.begin()
        XCTAssertEqual(state.sample(bundleID: "com.apple.Terminal", idleSeconds: 0, during: old), [])
        XCTAssertNil(state.interrupt(.sleep, during: old))
        XCTAssertTrue(state.canSample(current))
        XCTAssertNil(state.interrupt(.session, during: current))
        state.resume(.session, during: old)
        XCTAssertFalse(state.canSample(current))
    }
}

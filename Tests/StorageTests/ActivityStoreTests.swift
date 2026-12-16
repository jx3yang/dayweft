import Foundation
import XCTest
@testable import DayweftCore
#if os(macOS)
import CryptoKit
#endif

private struct FakeCipher: SnapshotCipher {
    let tag: UInt8
    func seal(_ data: Data) throws -> Data { Data([tag] + data.reversed()) }
    func open(_ data: Data) throws -> Data {
        guard data.first == tag else { throw SnapshotError.unavailable }
        return Data(data.dropFirst().reversed())
    }
}

final class ActivityStoreTests: XCTestCase {
    private var directory: URL!
    private var file: URL { directory.appendingPathComponent("activity.v1") }
    private let sample = ActivityRecord(at: Date(timeIntervalSince1970: 123), category: .terminal)

    override func setUp() {
        super.setUp()
        directory = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
    }

    override func tearDown() {
        try? FileManager.default.removeItem(at: directory)
        super.tearDown()
    }

    private func store() -> SnapshotStore {
        SnapshotStore(directory: directory) { _ in FakeCipher(tag: 1) }
    }

    func testEmptyStartDoesNotTouchKeychainOrDisk() throws {
        let snapshot = SnapshotStore(directory: directory) { _ in
            XCTFail("No key should be requested")
            throw SnapshotError.unavailable
        }
        XCTAssertEqual(try snapshot.load(), [])
        try snapshot.save([])
        XCTAssertFalse(FileManager.default.fileExists(atPath: directory.path))
    }

    func testPreparationChecksKeyAndWriteAccessBeforeCapture() throws {
        var available = false
        let snapshot = SnapshotStore(directory: directory) { _ in
            guard available else { throw SnapshotError.unavailable }
            return FakeCipher(tag: 1)
        }
        XCTAssertEqual(try snapshot.load(), [])
        XCTAssertThrowsError(try snapshot.prepareForCapture())
        XCTAssertFalse(FileManager.default.fileExists(atPath: file.path))
        available = true
        try snapshot.prepareForCapture()
        XCTAssertTrue(FileManager.default.fileExists(atPath: file.path))
        XCTAssertEqual(try store().load(), [])
        try snapshot.save([sample])
        available = false
        XCTAssertThrowsError(try snapshot.prepareForCapture())
        available = true
        try snapshot.prepareForCapture()
        XCTAssertEqual(try store().load(), [sample])
    }

    func testSealedSnapshotSurvivesRestartAndForget() throws {
        let first = store()
        let another = ActivityRecord(at: Date(timeIntervalSince1970: 234), category: .idle)
        try first.save([sample, another])
        let bytes = try Data(contentsOf: file)
        XCTAssertNil(bytes.range(of: Data("terminal".utf8)))
        for (url, permissions) in [(directory!, 0o700), (file, 0o600)] {
            let attrs = try FileManager.default.attributesOfItem(atPath: url.path)
            XCTAssertEqual((attrs[.posixPermissions] as? NSNumber)?.intValue, permissions)
        }
        let second = store()
        XCTAssertEqual(try second.load(), [sample, another])
        try second.save([another])
        XCTAssertEqual(try store().load(), [another])
        try second.save([])
        XCTAssertEqual(try store().load(), [])
        XCTAssertEqual(try FileManager.default.contentsOfDirectory(atPath: directory.path), ["activity.v1"])
    }

    func testUnavailableOrReplacedKeyPreservesOriginal() throws {
        var tag: UInt8? = 1
        var creationRequests = 0
        let snapshot = SnapshotStore(directory: directory) { allowCreation in
            if allowCreation { creationRequests += 1 }
            guard let tag else { throw SnapshotError.unavailable }
            return FakeCipher(tag: tag)
        }
        try snapshot.save([sample])
        let original = try Data(contentsOf: file)
        tag = nil
        XCTAssertThrowsError(try snapshot.save([]))
        tag = 2
        XCTAssertThrowsError(try snapshot.save([]))
        XCTAssertThrowsError(try snapshot.load())
        XCTAssertEqual(try Data(contentsOf: file), original)
        XCTAssertEqual(creationRequests, 1)
    }

    func testCorruptionAndStaleSnapshotsCannotUndoDeletion() throws {
        let stale = store()
        try stale.save([sample])
        let other = store()
        XCTAssertEqual(try other.load(), [sample])
        try other.save([])
        XCTAssertThrowsError(try stale.save([sample]))
        XCTAssertEqual(try store().load(), [])
        let broken = Data([1, 255, 127])
        try broken.write(to: file)
        XCTAssertThrowsError(try other.load())
        XCTAssertThrowsError(try other.save([sample]))
        XCTAssertEqual(try Data(contentsOf: file), broken)
    }

    #if os(macOS)
    func testGCMUsesFreshNoncesAndRejectsTampering() throws {
        let cipher = ActivityCipher(key: SymmetricKey(size: .bits256))
        let data = Data("synthetic private event".utf8)
        let bytes = try cipher.seal(data)
        XCTAssertNotEqual(bytes, try cipher.seal(data))
        XCTAssertEqual(try cipher.open(bytes), data)
        XCTAssertNil(bytes.range(of: data))
        var damaged = bytes
        damaged[damaged.startIndex] ^= 1
        XCTAssertThrowsError(try cipher.open(damaged))
        let wrong = ActivityCipher(key: SymmetricKey(size: .bits256))
        XCTAssertThrowsError(try wrong.open(bytes))
    }
    #endif
}

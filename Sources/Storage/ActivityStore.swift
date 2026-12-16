import Foundation
#if os(macOS)
import Darwin
#elseif os(Linux)
import Glibc
#endif

public protocol ActivityStore {
    func load() throws -> [ActivityRecord]
    func save(_ records: [ActivityRecord]) throws
}

/// Storage failures never carry paths, payloads or Keychain diagnostics to the UI.
enum SnapshotError: Error, Equatable {
    case unavailable
    case changed
}

protocol SnapshotCipher {
    func seal(_ data: Data) throws -> Data
    func open(_ data: Data) throws -> Data
}

/// Used by one serialized capture controller. Refuse to replace a snapshot that
/// changed since that controller last read it, including after a failed load.
final class SnapshotStore: ActivityStore {
    private let directory: URL
    private let key: (_ allowCreation: Bool) throws -> any SnapshotCipher
    private let manager = FileManager.default
    private let maxBytes = 8 * 1_024 * 1_024
    private var file: URL { directory.appendingPathComponent("activity.v1") }
    private var lastRead: Data?

    init(directory: URL, key: @escaping (Bool) throws -> any SnapshotCipher) {
        self.directory = directory
        self.key = key
    }

    func load() throws -> [ActivityRecord] {
        lastRead = nil
        do {
            guard let bytes = try readSnapshot() else { return [] }
            let opened = try key(false).open(bytes)
            let records = try JSONDecoder().decode([ActivityRecord].self, from: opened)
            lastRead = bytes
            return records
        } catch {
            throw SnapshotError.unavailable
        }
    }

    /// Explicit consent boundary. Write the sealed snapshot before observers
    /// start so a new key or a write failure is handled without any collection.
    func prepareForCapture() throws {
        try persist(replacement: nil)
    }

    func save(_ records: [ActivityRecord]) throws {
        try persist(replacement: records)
    }

    private func persist(replacement: [ActivityRecord]?) throws {
        do {
            let current = try readSnapshot()
            guard current == lastRead else { throw SnapshotError.changed }
            if current == nil && replacement?.isEmpty == true { return }
            // Revalidate on every save. An unavailable or replaced key must
            // never silently turn an existing journal into a new journal.
            let cipher = try key(current == nil)
            let previous = try current.map { try cipher.open($0) }
            let plaintext = try replacement.map { try JSONEncoder().encode($0) }
            let bytes = try cipher.seal(plaintext ?? previous ?? Data("[]".utf8))
            guard !bytes.isEmpty, bytes.count <= maxBytes else { throw SnapshotError.unavailable }
            try replace(with: bytes)
            lastRead = bytes
        } catch let error as SnapshotError {
            throw error
        } catch {
            throw SnapshotError.unavailable
        }
    }

    private func readSnapshot() throws -> Data? {
        do {
            let attrs = try manager.attributesOfItem(atPath: file.path)
            guard attrs[.type] as? FileAttributeType == .typeRegular,
                  let size = attrs[.size] as? NSNumber, (1...maxBytes).contains(size.intValue)
            else { throw SnapshotError.unavailable }
            let bytes = try Data(contentsOf: file)
            guard bytes.count == size.intValue else { throw SnapshotError.unavailable }
            return bytes
        } catch let error as CocoaError where error.code == .fileReadNoSuchFile || error.code == .fileNoSuchFile {
            return nil
        }
    }

    private func replace(with bytes: Data) throws {
        let permissions: [FileAttributeKey: Any] = [.posixPermissions: 0o700]
        try manager.createDirectory(at: directory, withIntermediateDirectories: true, attributes: permissions)
        let attrs = try manager.attributesOfItem(atPath: directory.path)
        guard attrs[.type] as? FileAttributeType == .typeDirectory else { throw SnapshotError.unavailable }
        try manager.setAttributes(permissions, ofItemAtPath: directory.path)

        // Only sealed data reaches disk. Rename within the same directory to
        // preserve the previous snapshot on failure and publish mode 0600.
        let staged = directory.appendingPathComponent(UUID().uuidString)
        try bytes.write(to: staged, options: .withoutOverwriting)
        defer { try? manager.removeItem(at: staged) }
        try manager.setAttributes([.posixPermissions: 0o600], ofItemAtPath: staged.path)
        guard rename(staged.path, file.path) == 0 else { throw SnapshotError.unavailable }
    }
}

#if os(macOS)
import CryptoKit
import Foundation
import Security

/// On first run, Keychain access starts when the user requests capture.
public final class EncryptedActivityStore: ActivityStore {
    private let store: SnapshotStore

    public init() throws {
        let root = try FileManager.default.url(for: .applicationSupportDirectory,
                                               in: .userDomainMask, appropriateFor: nil, create: false)
        store = SnapshotStore(directory: root.appendingPathComponent("Dayweft", isDirectory: true)) {
            try ActivityCipher.fromKeychain(allowCreation: $0)
        }
    }

    public func prepareForCapture() throws { try store.prepareForCapture() }
    public func load() throws -> [ActivityRecord] { try store.load() }
    public func save(_ records: [ActivityRecord]) throws { try store.save(records) }
}

struct ActivityCipher: SnapshotCipher {
    let key: SymmetricKey
    private static let context = Data("Dayweft.activity.v1".utf8)

    func seal(_ data: Data) throws -> Data {
        guard let combined = try AES.GCM.seal(data, using: key, authenticating: Self.context).combined
        else { throw SnapshotError.unavailable }
        return combined
    }

    func open(_ data: Data) throws -> Data {
        let box = try AES.GCM.SealedBox(combined: data)
        return try AES.GCM.open(box, using: key, authenticating: Self.context)
    }

    static func fromKeychain(allowCreation: Bool) throws -> ActivityCipher {
        let identity: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: "com.jx3yang.dayweft.activity",
            kSecAttrAccount as String: "snapshot-v1"
        ]
        var query = identity
        query[kSecReturnData as String] = true
        query[kSecMatchLimit as String] = kSecMatchLimitOne
        var item: CFTypeRef?
        let status = SecItemCopyMatching(query as CFDictionary, &item)
        if status == errSecSuccess, let data = item as? Data, data.count == 32 {
            return ActivityCipher(key: SymmetricKey(data: data))
        }
        guard allowCreation, status == errSecItemNotFound else { throw SnapshotError.unavailable }

        let newKey = SymmetricKey(size: .bits256)
        var attributes = identity
        attributes[kSecValueData as String] = newKey.withUnsafeBytes { Data($0) }
        guard SecItemAdd(attributes as CFDictionary, nil) == errSecSuccess
        else { throw SnapshotError.unavailable }
        return ActivityCipher(key: newKey)
    }
}
#endif

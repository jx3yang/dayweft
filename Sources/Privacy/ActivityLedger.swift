import Foundation

/// Keep each consent check and its synchronous snapshot replacement in one turn.
/// The app owns this value on the main actor. No raw observer queue is persisted.
public final class ActivityLedger {
    private let store: any ActivityStore
    private var generation: UUID?
    private var enabled = Set<ActivityCategory>()
    private var active: ActivityCategory?
    public private(set) var records: [ActivityRecord] = []
    public var recording: Bool { generation != nil }
    public static let recordLimit = 4_096
    public static let retention: TimeInterval = 7 * 86400

    public init(store: any ActivityStore) { self.store = store }

    public func load(now: Date) throws {
        guard !recording else { return }
        try transaction {
            let saved = try store.load()
            guard Set(saved.map(\.id)).count == saved.count,
                  zip(saved, saved.dropFirst()).allSatisfy({ $0.at <= $1.at })
            else { throw LedgerError.invalidHistory }
            records = saved
            try prune(now: now)
        }
    }

    /// A fresh token fences off delayed callbacks from every earlier run.
    public func start(enabled: Set<ActivityCategory>, now: Date) throws -> UUID {
        guard !recording, !enabled.isEmpty, !enabled.contains(.idle)
        else { throw LedgerError.invalidSelection }
        try load(now: now)
        guard records.last.map({ $0.at <= now }) ?? true else { throw LedgerError.clockChanged }
        let token = UUID()
        self.enabled = enabled
        generation = token
        return token
    }

    public func receive(_ category: ActivityCategory, token: UUID, now: Date) throws {
        guard generation == token else { return }
        let next = enabled.contains(category) ? category : nil
        guard active != next else { return }
        try transaction {
            guard records.last.map({ $0.at <= now }) ?? true else { throw LedgerError.clockChanged }
            let event = ActivityRecord(at: now, category: next ?? .idle)
            try replace(records + [event], now: now)
            active = next
        }
    }

    public func pause(now: Date) throws {
        let hadActivity = active != nil
        revoke()
        if hadActivity {
            try transaction {
                guard records.last.map({ $0.at <= now }) ?? true else { throw LedgerError.clockChanged }
                try replace(records + [ActivityRecord(at: now, category: .idle)], now: now)
            }
        }
    }

    public func forget(since cutoff: Date, now: Date) throws {
        revoke()
        try load(now: now)
        try transaction { try replace(records.filter { $0.at < cutoff }, now: now) }
    }

    public func prune(now: Date) throws {
        try transaction { try replace(records, now: now) }
    }

    private func replace(_ next: [ActivityRecord], now: Date) throws {
        let cutoff = now.addingTimeInterval(-Self.retention)
        let kept = Array(next.suffix(Self.recordLimit).filter { $0.at > cutoff })
        guard kept != records else { return }
        try store.save(kept)
        records = kept
    }

    private func revoke() {
        generation = nil
        enabled.removeAll()
        active = nil
    }

    private func transaction(_ work: () throws -> Void) throws {
        do { try work() }
        catch {
            revoke()
            records.removeAll()
            throw error
        }
    }

    private enum LedgerError: Error { case invalidSelection, invalidHistory, clockChanged }
}

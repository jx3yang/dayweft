import Foundation

/// A foreground sample may close one interval and open the next.
/// The identifier and inactivity measurement are never retained.
struct ActivityTransitions {
    enum Interruption: Hashable, Sendable { case display, sleep, session }

    private var interruptions: Set<Interruption> = []
    private var current: ActivityCategory = .idle
    private var generation: UUID?

    mutating func begin() -> UUID {
        self = Self()
        let id = UUID()
        generation = id
        return id
    }

    mutating func end() {
        self = Self()
    }

    func canSample(_ id: UUID) -> Bool {
        generation == id && interruptions.isEmpty
    }

    mutating func interrupt(_ reason: Interruption, during id: UUID) -> ActivityCategory? {
        guard generation == id else { return nil }
        interruptions.insert(reason)
        return transition(to: .idle)
    }

    mutating func resume(_ reason: Interruption, during id: UUID) {
        guard generation == id else { return }
        interruptions.remove(reason)
    }

    mutating func sample(bundleID: String?, idleSeconds: Double, during id: UUID) -> [ActivityCategory] {
        guard canSample(id) else { return [] }
        guard (0..<300).contains(idleSeconds), let bundleID else {
            return transition(to: .idle).map { [$0] } ?? []
        }
        let next: ActivityCategory
        switch bundleID {
        case "com.apple.dt.Xcode", "com.microsoft.VSCode", "com.todesktop.230313mzl4w4u92":
            next = .editor
        case "com.apple.Terminal", "com.googlecode.iterm2":
            next = .terminal
        default:
            next = .idle
        }
        let previous = current
        guard let change = transition(to: next) else { return [] }
        // Close the old interval even when the caller filters out the new category.
        return previous != .idle && change != .idle ? [.idle, change] : [change]
    }

    private mutating func transition(to next: ActivityCategory) -> ActivityCategory? {
        guard next != current else { return nil }
        current = next
        return next
    }
}

#if os(macOS)
import Combine
import DayweftCore
import Foundation

@MainActor
final class LiveController: ObservableObject {
    @Published private(set) var recording = false
    @Published private(set) var records: [ActivityRecord] = []
    @Published private(set) var enabled = Set<ActivityCategory>()
    @Published private(set) var errorMessage: String?

    private var storage: EncryptedActivityStore?
    private var ledger: ActivityLedger?
    private let observer = SystemObserver()
    private var maintenance: Timer?

    var recap: String {
        ActivityRecap(records: records, now: Date(), calendar: .current).summary
    }

    func toggle(_ category: ActivityCategory) {
        guard !recording, category != .idle else { return }
        if !enabled.insert(category).inserted { enabled.remove(category) }
    }

    func load() {
        guard !recording else { return }
        perform { ledger in try ledger.load(now: Date()) }
    }

    func start() {
        guard !recording, !enabled.isEmpty else { return }
        perform { ledger in
            try ledger.load(now: Date())
            guard let storage else { throw CocoaError(.fileReadUnknown) }
            try storage.prepareForCapture()
            let token = try ledger.start(enabled: enabled, now: Date())
            recording = true
            observer.start { [weak self] category in
                self?.perform { try $0.receive(category, token: token, now: Date()) }
            }
        }
    }

    func pause() {
        observer.stop()
        perform { try $0.pause(now: Date()) }
    }

    func forgetLast15Minutes() {
        forget(since: Date().addingTimeInterval(-900))
    }

    func eraseAll() { forget(since: .distantPast) }

    private func forget(since cutoff: Date) {
        guard !recording else { return }
        perform { try $0.forget(since: cutoff, now: Date()) }
    }

    private func perform(_ action: (ActivityLedger) throws -> Void) {
        do {
            if ledger == nil {
                let store = try EncryptedActivityStore()
                storage = store
                ledger = ActivityLedger(store: store)
            }
            guard let current = ledger else { return }
            errorMessage = nil
            try action(current)
            // start() can synchronously deliver a sample and fail on its first save.
            guard current === ledger else { return }
            records = current.records
            recording = current.recording
            if maintenance == nil {
                let timer = Timer(timeInterval: 300, repeats: true) { [weak self] _ in
                    MainActor.assumeIsolated {
                        self?.perform { try $0.prune(now: Date()) }
                    }
                }
                maintenance = timer
                RunLoop.main.add(timer, forMode: .common)
            }
        } catch {
            observer.stop()
            maintenance?.invalidate()
            maintenance = nil
            ledger = nil
            storage = nil
            records = []
            recording = false
            errorMessage = "Activity paused. Check your Keychain, clock and local storage, then reopen My activity. Changes may not have been saved."
        }
    }
}
#endif

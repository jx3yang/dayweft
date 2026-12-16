#if os(macOS)
import AppKit
import CoreGraphics

/// Start only after consent. The owner is responsible for closing its interval on pause.
@MainActor
public final class SystemObserver {
    private let center = NSWorkspace.shared.notificationCenter
    private var tokens: [NSObjectProtocol] = []
    private var timer: Timer?
    private var transitions = ActivityTransitions()
    private var receive: (@MainActor (ActivityCategory) -> Void)?

    public init() {}

    public func start(_ receive: @escaping @MainActor (ActivityCategory) -> Void) {
        stop()
        let generation = transitions.begin()
        self.receive = receive

        listen(NSWorkspace.didActivateApplicationNotification) { observer in
            observer.sample(generation)
        }
        let boundaries: [(ActivityTransitions.Interruption, Notification.Name, Notification.Name)] = [
            (.display, NSWorkspace.screensDidSleepNotification, NSWorkspace.screensDidWakeNotification),
            (.sleep, NSWorkspace.willSleepNotification, NSWorkspace.didWakeNotification),
            (.session, NSWorkspace.sessionDidResignActiveNotification, NSWorkspace.sessionDidBecomeActiveNotification)
        ]
        for (reason, leaving, returning) in boundaries {
            listen(leaving) { observer in
                if let event = observer.transitions.interrupt(reason, during: generation) {
                    observer.receive?(event)
                }
            }
            listen(returning) { observer in
                observer.transitions.resume(reason, during: generation)
                observer.sample(generation)
            }
        }

        let timer = Timer(timeInterval: 10, repeats: true) { [weak self] _ in
            MainActor.assumeIsolated { self?.sample(generation) }
        }
        timer.tolerance = 1
        self.timer = timer
        RunLoop.main.add(timer, forMode: .common)
        sample(generation)
    }

    public func stop() {
        transitions.end()
        receive = nil
        timer?.invalidate()
        timer = nil
        for token in tokens { center.removeObserver(token) }
        tokens.removeAll()
    }

    deinit {
        timer?.invalidate()
        for token in tokens { center.removeObserver(token) }
    }

    private func listen(_ name: Notification.Name,
                        perform: @escaping @MainActor (SystemObserver) -> Void) {
        let token = center.addObserver(forName: name, object: nil, queue: .main) { [weak self] _ in
            MainActor.assumeIsolated {
                if let self { perform(self) }
            }
        }
        tokens.append(token)
    }

    private func sample(_ generation: UUID) {
        guard transitions.canSample(generation) else { return }
        // Query elapsed time only. No event tap or keystroke data.
        let kinds: [CGEventType] = [.keyDown, .mouseMoved, .leftMouseDown, .rightMouseDown,
                                    .otherMouseDown, .scrollWheel, .leftMouseDragged]
        var idle = Double.infinity
        for kind in kinds {
            let seconds = CGEventSource.secondsSinceLastEventType(.combinedSessionState, eventType: kind)
            guard seconds.isFinite && seconds >= 0 else {
                idle = .infinity
                break
            }
            idle = min(idle, seconds)
        }
        let id = NSWorkspace.shared.frontmostApplication?.bundleIdentifier
        for event in transitions.sample(bundleID: id, idleSeconds: idle, during: generation) {
            guard transitions.canSample(generation) else { return }
            receive?(event)
        }
    }
}
#endif

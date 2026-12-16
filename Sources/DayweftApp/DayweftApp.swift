#if os(macOS)
import AppKit
import DayweftCore
import SwiftUI

@main
@MainActor
struct DayweftApp: App {
    // Keep recording state and the sample timeline alive across panel reopenings.
    @StateObject private var live = LiveController()
    @State private var session: DemoSession? = try? DemoSession()
    @State private var page = Page.demo

    private enum Page: Hashable { case demo, activity, recall }

    var body: some Scene {
        MenuBarExtra {
            VStack(spacing: 0) {
                HStack(spacing: 9) {
                    Image(systemName: "square.stack.3d.up.fill")
                        .font(.title2)
                        .foregroundStyle(Color.accentColor)
                    Text("Dayweft").font(.system(.title3, design: .rounded).bold())
                    Spacer()
                    if live.recording {
                        Label("Recording", systemImage: "record.circle.fill")
                            .foregroundStyle(.red)
                        Button("Pause") { live.pause() }
                    } else {
                        Label("Paused", systemImage: "pause.circle")
                            .foregroundStyle(.secondary)
                    }
                }
                .font(.callout.weight(.medium))
                .padding(.vertical, 14)

                Picker("View", selection: $page) {
                    Text("Synthetic demo").tag(Page.demo)
                    Text("My activity")
                        .tag(Page.activity)
                        .help("Open local history using Keychain. Recording starts only when you choose it.")
                    Text("Recall").tag(Page.recall).help("Explore the same local history using Keychain.")
                }
                .labelsHidden()
                .pickerStyle(.segmented)
                .padding(.bottom, 12)

                Divider()
                if let message = live.errorMessage {
                    Label(message, systemImage: "exclamationmark.triangle.fill")
                        .font(.callout)
                        .fixedSize(horizontal: false, vertical: true)
                        .padding(10)
                        .frame(maxWidth: .infinity, alignment: .leading)
                        .background(Color.orange.opacity(0.12))
                }
                Group {
                    switch page {
                    case .demo:
                        ReplayPanel(session: $session)
                    case .activity:
                        ActivityPanel(live: live)
                    case .recall:
                        RecallPanel(live: live)
                    }
                }
                .frame(maxWidth: .infinity, maxHeight: .infinity)
                .padding(.horizontal, -18)

                Divider()
                HStack {
                    Label("On this Mac only", systemImage: "lock.shield")
                        .foregroundStyle(.secondary)
                    Spacer()
                    Button("Quit Dayweft") {
                        if live.recording { live.pause() }
                        NSApp.terminate(nil)
                    }
                    .keyboardShortcut("q")
                }
                .font(.callout)
                .padding(.vertical, 11)
            }
            .padding(.horizontal, 18)
            .frame(width: 432, height: 580)
        } label: {
            Label(live.recording ? "Dayweft recording" : "Dayweft paused",
                  systemImage: live.recording ? "record.circle" : "square.stack.3d.up")
        }
        .menuBarExtraStyle(.window)
    }
}
#endif

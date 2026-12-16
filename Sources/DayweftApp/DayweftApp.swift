#if os(macOS)
import AppKit
import DayweftCore
import SwiftUI

@main
struct DayweftApp: App {
    // The demo should survive closing and reopening the menu bar panel.
    @State private var session: DemoSession? = try? DemoSession()

    var body: some Scene {
        MenuBarExtra("Dayweft", systemImage: "square.stack.3d.up") {
            VStack(spacing: 0) {
                HStack {
                    Label("Dayweft", systemImage: "square.stack.3d.up")
                        .font(.headline)
                    Spacer()
                    Text("Synthetic demo")
                        .font(.caption.weight(.medium))
                        .padding(.horizontal, 9)
                        .padding(.vertical, 4)
                        .background(.quaternary, in: Capsule())
                }
                .padding(16)

                if let demo = Binding($session) {
                    Picker("Scenario", selection: Binding(
                        get: { demo.wrappedValue.scenario },
                        set: { session = try? DemoSession($0) }
                    )) {
                        Text("Single project").tag(DemoScenario.resume)
                        Text("Project switch").tag(DemoScenario.switching)
                    }
                    .pickerStyle(.segmented)
                    .labelsHidden()
                    .padding([.horizontal, .bottom], 16)
                    ResumeView(session: demo).id(demo.wrappedValue.scenario)
                } else {
                    Label("The sample timeline couldn’t be loaded.", systemImage: "exclamationmark.triangle")
                        .padding()
                }

                Divider()
                HStack {
                    Label("No activity recorded", systemImage: "lock")
                        .foregroundStyle(.secondary)
                    Spacer()
                    Button("Quit Dayweft") { NSApp.terminate(nil) }
                        .keyboardShortcut("q")
                }
                .font(.callout)
                .padding(.horizontal, 16)
                .padding(.vertical, 12)
            }
            .frame(width: 400)
        }
        .menuBarExtraStyle(.window)
    }
}

private struct ResumeView: View {
    @Binding var session: DemoSession
    @State private var selectedID: String?

    var body: some View {
        ScrollViewReader { scroll in
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    VStack(alignment: .leading, spacing: 6) {
                        Text(session.day)
                            .font(.subheadline)
                            .foregroundStyle(.secondary)
                        Text("Where did I leave off yesterday?")
                            .font(.title2.weight(.semibold))
                    }

                    VStack(alignment: .leading, spacing: 10) {
                        if let name = session.projectName {
                            Label(name, systemImage: "folder.fill")
                                .font(.headline)
                            ForEach(session.facts) { fact in
                                Button {
                                    selectedID = fact.id
                                    scroll.scrollTo(fact.id, anchor: .center)
                                } label: {
                                    HStack {
                                        Text(fact.text)
                                            .foregroundStyle(.primary)
                                            .multilineTextAlignment(.leading)
                                        Spacer()
                                        Label(fact.time, systemImage: "arrow.down.circle")
                                            .font(.caption.monospacedDigit())
                                            .foregroundStyle(Color.accentColor)
                                            .fixedSize()
                                    }
                                    .contentShape(Rectangle())
                                }
                                .buttonStyle(.plain)
                                .help("Show supporting event")
                                .accessibilityHint("Highlights the supporting event in the timeline")
                            }
                            Divider()
                            Label("Test results are unknown.", systemImage: "questionmark.circle")
                                .font(.callout)
                                .foregroundStyle(.secondary)
                        } else {
                            Text("No project changes remain in this replay.")
                                .foregroundStyle(.secondary)
                        }
                    }
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .padding(14)
                    .background(.background, in: RoundedRectangle(cornerRadius: 12))

                    VStack(spacing: 4) {
                        HStack {
                            Text("Timeline").font(.headline)
                            Spacer()
                            if session.hiddenCount > 0 {
                                Text("\(session.hiddenCount) hidden")
                                    .font(.caption)
                                    .foregroundStyle(.secondary)
                            }
                            Button("Reset demo") {
                                selectedID = nil
                                session.reset()
                            }
                            .controlSize(.small)
                            .disabled(session.hiddenCount == 0)
                        }
                        .padding(.bottom, 4)

                        if session.timeline.isEmpty {
                            Text("Reset the demo to restore all sample events.")
                                .foregroundStyle(.secondary)
                                .padding(.vertical, 12)
                        }

                        ForEach(session.timeline) { row in
                            eventRow(row).id(row.id)
                        }
                    }
                }
                .padding(.horizontal, 16)
                .padding(.bottom, 12)
            }
            .frame(height: 420)
        }
    }

    private func eventRow(_ row: DisplayRow) -> some View {
        let selected = selectedID == row.id
        return HStack(spacing: 8) {
            Text(row.time)
                .font(.caption.monospacedDigit())
                .foregroundStyle(.secondary)
                .frame(minWidth: 58, alignment: .trailing)
            Image(systemName: selected ? "arrow.right.circle.fill" : row.symbol)
                .frame(width: 16)
                .foregroundStyle(selected ? Color.accentColor : Color.secondary)
            VStack(alignment: .leading, spacing: 2) {
                if let alias = row.project {
                    Text(alias).font(.caption).foregroundStyle(.secondary)
                }
                Text(row.text).font(.callout)
            }
                .frame(maxWidth: .infinity, alignment: .leading)
                .accessibilityAddTraits(selected ? .isSelected : [])
            Button {
                selectedID = nil
                session.forget(row.id)
            } label: {
                Image(systemName: "minus.circle")
                    .frame(width: 22, height: 22)
                    .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .foregroundStyle(.secondary)
            .help("Hide this sample event until reset")
            .accessibilityLabel("Hide \(row.text) at \(row.time)")
        }
        .padding(5)
        .background(Color.accentColor.opacity(selected ? 0.15 : 0), in: RoundedRectangle(cornerRadius: 7))
    }
}
#endif

#if os(macOS)
import DayweftCore
import SwiftUI

struct ReplayPanel: View {
    @Binding var session: DemoSession?

    var body: some View {
        if let demo = Binding($session) {
            ResumeView(session: demo)
                .id(demo.wrappedValue.scenario)
                .overlay(alignment: .topTrailing) {
                    Menu {
                        Button("Single project") { session = try? DemoSession(.resume) }
                        Button("Project switch") { session = try? DemoSession(.switching) }
                    } label: {
                        Text(demo.wrappedValue.scenario == .resume ? "Single project" : "Project switch")
                    }
                    .fixedSize()
                    .controlSize(.small)
                    .padding(.trailing, 18)
                    .padding(.top, 12)
                    .accessibilityLabel("Sample scenario")
                }
        } else {
            Label("The sample timeline couldn’t be loaded.", systemImage: "exclamationmark.triangle")
        }
    }
}

private struct ResumeView: View {
    @Binding var session: DemoSession
    @State private var selectedID: String?

    var body: some View {
        ScrollViewReader { scroll in
            VStack(alignment: .leading, spacing: 0) {
                Text(session.day)
                    .font(.subheadline)
                    .foregroundStyle(.secondary)
                    .padding(.horizontal, 18)
                    .frame(height: 44)

                ScrollView {
                    VStack(alignment: .leading, spacing: 14) {
                        Text("Where did I leave off yesterday?")
                            .font(.system(.title2, design: .rounded).weight(.semibold))

                        VStack(alignment: .leading, spacing: 10) {
                            if let name = session.projectName {
                                Label(name, systemImage: "folder.fill")
                                    .font(.headline)
                                    .foregroundStyle(Color.accentColor)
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
                        .background(Color.accentColor.opacity(0.075), in: RoundedRectangle(cornerRadius: 12))

                        VStack(spacing: 4) {
                            HStack {
                                Text("Sample timeline").font(.headline)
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
                    .padding(.horizontal, 18)
                    .padding(.bottom, 12)
                }
            }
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

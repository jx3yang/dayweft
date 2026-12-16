#if os(macOS)
import DayweftCore
import SwiftUI

@MainActor
struct ActivityPanel: View {
    @ObservedObject var live: LiveController
    @State private var deletion: Deletion?
    @State private var expandedID: UUID?

    private enum Deletion: String {
        case recent = "Forget last 15 minutes"
        case all = "Erase all activity"
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            controls
            if !live.records.isEmpty {
                Text(live.recap)
                    .font(.callout.weight(.medium))
                    .fixedSize(horizontal: false, vertical: true)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .padding(10)
                    .background(Color.accentColor.opacity(0.08), in: RoundedRectangle(cornerRadius: 10))
            }
            history
            Divider()
            deletionControls
        }
        .padding(.horizontal, 18)
        .padding(.vertical, 12)
        .onAppear { live.load() }
        .onDisappear {
            deletion = nil
            expandedID = nil
        }
    }

    private var controls: some View {
        VStack(alignment: .leading, spacing: 9) {
            HStack {
                Text("Activity on this Mac").font(.headline)
                Spacer()
                if !live.recording {
                    Button("Start recording") { live.start() }
                        .buttonStyle(.borderedProminent)
                        .disabled(live.enabled.isEmpty || deletion != nil)
                }
            }
            Text("Save timestamps for selected app categories and when activity ends. No titles, typed text or commands are saved.")
                .font(.callout)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
            HStack(spacing: 20) {
                categoryToggle(.editor, title: "Editors")
                categoryToggle(.terminal, title: "Terminals")
                if live.recording {
                    Spacer()
                    Text("Pause to edit").foregroundStyle(.secondary)
                }
            }
            .disabled(live.recording || deletion != nil)
            .toggleStyle(.checkbox)
            Label("Opening this page uses Keychain for encrypted history.", systemImage: "key")
                .font(.caption)
                .foregroundStyle(.secondary)
        }
    }

    private func categoryToggle(_ category: ActivityCategory, title: String) -> some View {
        Toggle(title, isOn: Binding(
            get: { live.enabled.contains(category) },
            set: { selected in
                if live.enabled.contains(category) != selected { live.toggle(category) }
            }
        ))
    }

    private var history: some View {
        VStack(spacing: 6) {
            HStack {
                Text("Timeline").font(.headline)
                Spacer()
                Text("\(live.records.count) saved · 7-day history")
                    .font(.caption)
                    .foregroundStyle(.secondary)
                    .help("Up to \(ActivityLedger.recordLimit) events, newest first. Expand a row to inspect it.")
            }
            if live.records.isEmpty {
                VStack(spacing: 7) {
                    Image(systemName: "clock").font(.title2)
                    Text(emptyMessage)
                        .multilineTextAlignment(.center)
                        .font(.callout)
                }
                .foregroundStyle(.secondary)
                .frame(maxWidth: .infinity, maxHeight: .infinity)
            } else {
                ScrollView {
                    LazyVStack(spacing: 0) {
                        ForEach(live.records.reversed()) { record in
                            activityRow(record)
                        }
                    }
                }
                .privacySensitive()
            }
        }
    }

    private var emptyMessage: String {
        if live.errorMessage != nil { return "No history available." }
        if live.recording { return "Waiting for a selected app to come into focus." }
        return "Choose a category and start recording to see activity here."
    }

    private func activityRow(_ record: ActivityRecord) -> some View {
        let expanded = expandedID == record.id
        return DisclosureGroup(isExpanded: Binding(
            get: { expandedID == record.id },
            set: { expandedID = $0 ? record.id : nil }
        )) {
            VStack(alignment: .leading, spacing: 3) {
                Text("Category · \(record.category.rawValue)")
                Text(record.at.ISO8601Format())
                Text(record.id.uuidString)
                if record.category == .idle {
                    Text("An interval can end when you leave a selected app or become inactive.")
                }
            }
            .font(.caption.monospaced())
            .textSelection(.enabled)
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(.vertical, 6)
        } label: {
            HStack {
                switch record.category {
                case .editor: Label("Editor", systemImage: "chevron.left.forwardslash.chevron.right")
                case .terminal: Label("Terminal", systemImage: "terminal")
                case .idle: Label("Interval ended", systemImage: "pause.circle")
                }
                Spacer()
                Text(record.at.formatted(date: .abbreviated, time: .standard))
                    .font(.caption.monospacedDigit())
                    .foregroundStyle(.secondary)
            }
        }
        .padding(6)
        .background(Color.accentColor.opacity(expanded ? 0.07 : 0), in: RoundedRectangle(cornerRadius: 8))
    }

    @ViewBuilder private var deletionControls: some View {
        if let pending = deletion {
            HStack {
                Text("\(pending.rawValue)? This can’t be undone.")
                    .font(.callout)
                    .fixedSize(horizontal: false, vertical: true)
                Spacer()
                Button("Cancel") { deletion = nil }
                Button("Delete", role: .destructive) {
                    deletion = nil
                    expandedID = nil
                    switch pending {
                    case .recent: live.forgetLast15Minutes()
                    case .all: live.eraseAll()
                    }
                }
            }
        } else if live.recording {
            Label("Pause recording to delete activity.", systemImage: "pause.circle")
                .font(.callout)
                .foregroundStyle(.secondary)
        } else {
            HStack {
                Button(Deletion.recent.rawValue) { deletion = .recent }
                    .disabled(live.records.isEmpty)
                Spacer()
                Button(Deletion.all.rawValue, role: .destructive) { deletion = .all }
                    .disabled(live.records.isEmpty && live.errorMessage == nil)
            }
        }
    }
}
#endif

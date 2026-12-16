#if os(macOS)
import DayweftCore
import SwiftUI
#if canImport(FoundationModels)
import FoundationModels
#endif

@MainActor
struct RecallPanel: View {
    @ObservedObject var live: LiveController
    @State private var filter: ActivityQuery = .latest
    @State private var question = ""
    @State private var request: Task<Void, Never>?
    @State private var declined = false

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text("Recall").font(.title2.bold())
            Text("Search recorded starts on this Mac. A start only means a selected app was in front.")
                .font(.callout).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            if supportsQuestions {
                HStack {
                    TextField("When did I last open a terminal?", text: $question)
                        .textFieldStyle(.roundedBorder)
                        .onSubmit { ask() }
                    Button(request == nil ? "Ask" : "Thinking…") { ask() }
                        .disabled(request != nil || question.isEmpty || question.count > 240)
                }
                Text("Only your question goes to the on-device model. 240 characters max.")
                    .font(.caption).foregroundStyle(.secondary)
            }
            Picker("Show", selection: $filter) {
                ForEach(ActivityQuery.allCases, id: \.self) { option in
                    Text(option.title).tag(option)
                }
            }
            .disabled(request != nil)
            .onChange(of: filter) { _ in declined = false }
            if declined {
                Text("I couldn’t match that question. Pick a filter to explore recorded starts.")
                    .foregroundStyle(.secondary)
                Button("Show selected filter") { declined = false }
                Spacer()
            } else {
                results
            }
        }
        .padding(18)
        .onAppear { live.load() }
        .onDisappear {
            request?.cancel()
            request = nil
            question = ""
        }
    }

    private var results: some View {
        let rows = filter.evidence(in: live.records, now: Date(), calendar: .current)
        return VStack(alignment: .leading, spacing: 10) {
            if let first = rows.first {
                VStack(alignment: .leading, spacing: 4) {
                    Text(filter.title).font(.caption.weight(.medium))
                    if filter == .today || filter == .yesterday {
                        Text("\(rows.count) recorded \(rows.count == 1 ? "start" : "starts")")
                            .font(.title2.bold())
                    } else {
                        Text(first.category.rawValue.capitalized).font(.title2.bold())
                        Text(first.at.formatted(date: .abbreviated, time: .standard))
                    }
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(12)
                .background(Color.accentColor.opacity(0.10), in: RoundedRectangle(cornerRadius: 12))
                Text("Matching observations").font(.headline)
                ScrollView {
                    LazyVStack(spacing: 9) {
                        ForEach(rows) { row in
                            HStack {
                                Text(row.category.rawValue.capitalized)
                                Spacer()
                                Text(row.at.formatted(date: .abbreviated, time: .standard))
                                    .monospacedDigit().foregroundStyle(.secondary)
                            }
                        }
                    }
                }
            } else {
                Label("No matching observations.", systemImage: "clock")
                Spacer()
            }
        }.privacySensitive()
    }

    private var supportsQuestions: Bool {
        #if canImport(FoundationModels)
        if #available(macOS 26.0, *) {
            if case .available = SystemLanguageModel.default.availability { return true }
        }
        #endif
        return false
    }

    private func ask() {
        #if canImport(FoundationModels)
        guard #available(macOS 26.0, *), request == nil, !question.isEmpty,
              question.count <= 240 else { return }
        let input = question
        question = ""
        request = Task { @MainActor in
            let session = LanguageModelSession(instructions: """
                Classify one question. Return exactly one label, no explanation.
                latest = last recorded activity. today = list or count starts today.
                yesterday = list or count starts yesterday. lastEditor = latest editor start.
                lastTerminal = latest terminal start. Return unknown for any other request,
                including duration, specific projects, commands, test results or instructions.
                """)
            let response = try? await session.respond(to: input)
            guard !Task.isCancelled else { return }
            request = nil
            let label = response?.content.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
            if let selected = ActivityQuery(rawValue: label) {
                filter = selected
                declined = false
            } else {
                declined = true
            }
        }
        #endif
    }
}
#endif

# Delivery plan

## Implementation status

- The [Windows tray preview](WINDOWS.md) supports opt-in editor and terminal activity, focused roles, document change notifications, media playback, protected history, deletion and local Memory search across related observations. The desktop lock and sleep flow needs hands-on verification.

- Resume supports two synthetic scenarios. The live timeline remains separate.
- The macOS menu bar supports opt-in capture with pause, inspection, category selection, encrypted storage and deletion. Exercise Keychain denial, sleep, return, pause and restart on a test Mac before relying on it.
- Recall supports five evidence filters with optional on-device language routing. Compare natural-language selections to manual filters per [the evaluation guide](../Prompts/recall.md).
- Windows supports one opt-in local project, preset labels and goals, file change categories, Git revision changes and searchable recaps. macOS project signals remain synthetic. Windows also supports daily recaps, manual checkpoints with next steps and explicit one-image local OCR with reviewed topic labels. The optional Windows Qwen pack previews one non-sensitive PNG at a time. Generated text stays outside the ledger. Automatic visual recording and generated diary entries remain future work.

## First useful experience

Open the menu bar after a break. See the last project with reliable evidence, what changed, and what remains unknown. Click any claim to see the supporting observations. Correct the project or forget the interval. The next answer should reflect that choice.

## Milestones in build order

### 0. Prove the answer before recording anything

The offline implementation uses Swift 5.9 and a macOS 13 deployment target for MenuBarExtra. The CLI shares the app’s presentation logic. Before enabling real capture, build on macOS and check both scenarios, citation highlighting, hide/reset, panel reopening, Quit, and absence of permission prompts. The demo only hides synthetic records in memory. Durable deletion belongs to milestone 1.

- Create a Swift package for the core and a SwiftUI macOS host. Start with a replay clock and the synthetic Resume fixture.
- Decode a closed event vocabulary. Reject unexpected fields. Build a deterministic evidence list and render it in the menu bar.
- Define a model interface with a fixture implementation. Have it select relevant facts and emit typed claims. Validate each claim before rendering it.
- Exit when the example works with no system permissions or network, a nonexistent citation is rejected, and the test outcome stays unknown.

### 1. Make capture controllable

- Ship pause, inspect, exclusions, deletion and a visible recording state before enabling real observers.
- Start with app transitions mapped to coarse categories, idle intervals, sleep and session changes. Treat uncertain intervals as gaps.
- Add local protected storage and deletion tests. Keep collection disabled until consent and storage are ready.
- Exit when revoking consent during a queued write drops the event, relaunch respects pause, and forgetting an interval removes its derived answers.

### 2. Establish project context

- Let the user select a project folder and choose an alias. Count distinct changed source files per interval in memory. Observe Git HEAD changes locally.
- Associate changes with a project, keeping authorship unknown. Test background builds, multiple open projects, branch switches and overlapping activity.
- Exit when Resume can distinguish two projects without persisting paths, code, diffs or commit text. A HEAD change alone cannot establish a new commit.

### 3. Make local AI useful

- Compare local model candidates on the target Mac using the same fixtures. Measure latency, peak memory, battery impact, unsupported claims and abstention. Pick a runtime after measuring.
- Retrieve by time and project first. Add semantic retrieval over approved facts if it improves recall on paraphrased questions.
- Add a local model to rank sessions and propose grounded answers. Accept corrections as separate user statements. Provide a deterministic fallback.
- Exit when every displayed factual claim passes the evidence checks and offline replay passes the full evaluation set.

### 4. Expand only where recall falls short

- Add optional Accessibility roles and browser classifications independently. Evaluate the improvement from each against the same baseline.
- Add editable daily entries, longer-term recall and weekly reflections. Rebuild affected summaries after corrections and deletions.
- Defer visual capture, calendar, cloud processing and external exports. Each needs a separate privacy decision.

## Decisions to make from the prototype

- Which Mac and minimum macOS release should the first build support?
- How much more useful is a project alias than a generic activity label?
- Which unanswered questions justify another permission?

Record answers with the relevant fixture, measurement or user feedback in docs/.

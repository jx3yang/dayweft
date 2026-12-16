# Architecture

Each platform ships a single desktop application with an in-process pipeline. SwiftUI hosts the macOS app. The [Windows app](WINDOWS.md) uses WPF and the notification area. Both use the same synthetic replay files. Live history stays in a separate, platform-specific encrypted snapshot. The following design describes the longer-term pipeline.

```text
Consent + policy → scoped observer → typed event gate → local store
                                                        ↓
User question → retrieval ← sessions ← interval reconstruction
                    ↓
              evidence bundle → local model → claim checks → answer
                    ↓                              ↓
              plain timeline                 inspect sources
```

## Event contract

Each event has a random ID, schema version, occurrence time, source, kind and a kind-specific payload. Record receipt time locally for late arrivals. Use UTC for storage and the user's calendar for day boundaries. Keep display aliases separate from event data. The [fixture](../Evals/Fixtures/resume.json) shows the replay envelope.

The gate accepts registered source and kind pairs only. Bound counts and identifiers, reject extra fields, and require current consent at write time. No dictionary of arbitrary metadata. A serialized Swift actor owns capture state and the current policy generation. Reject queued events from older generations.

## Reconstruction

Observe transitions and coalesce duplicates. Close active intervals at idle, lock, sleep, pause or lost permission. Gaps stay unknown. Track project file changes separately from foreground time. Filesystem observations can include automated work. Preserve overlapping signals without double-counting minutes.

## Model contract

Models receive a bounded set of sanitized facts with opaque IDs. They can rank facts, group sessions, propose interpretations and choose what to surface. They have no observer, shell, filesystem or network tools. Treat questions, aliases and imported text as data.

For Resume v1, require typed claims with evidence IDs. Verify source kinds, project, time, counts and ordering in code. Render accepted facts with local templates, substituting display names after validation. Show hypotheses separately. If validation fails or no model is available, show the factual timeline. An existing event ID alone does not prove a claim.

Keep event → session → claim dependencies, plus prompt and model versions. A correction can change the interpretation while preserving the original evidence. Forgetting must invalidate dependent results, including any in-flight generation, before the next read. Never train on personal events by default.

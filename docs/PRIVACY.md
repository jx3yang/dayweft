# Capture rules

Dayweft should help its owner remember work while minimizing exposure to sensitive content. Even timestamps and app categories can reveal habits. The design does not protect against a compromised operating system.

| Source | Allowed | Excluded |
| --- | --- | --- |
| System | Approved app category, time, coarse idle state | Keystrokes, pointer coordinates, clipboard, titles |
| Accessibility, optional | Allowlisted role and focus state | Text, values, labels, descriptions, selected text, UI tree dumps |
| Selected project folders | Opaque project ID, language and change counts | Paths, filenames, contents, secrets, generated files |
| Git, selected projects | Verified change category and counts | Messages, authors, remotes, raw diffs |
| Browser, optional | Approved site and resource category | Private or uncertain windows, raw URLs, queries, titles, page content |

## Windows storage

See the [Windows guide](WINDOWS.md) for current-user DPAPI, limits and deletion. Live data stays on its originating device.

## macOS storage

The app opens history when you enter My activity. Only an explicit Start begins observation. The live schema accepts an ID, timestamp, and editor, terminal or idle category. The UI rebuilds the recap from the remaining rows after deletion. Synthetic fixtures stay separate.

A bounded snapshot at `~/Library/Application Support/Dayweft/activity.v1` uses AES-GCM with a login Keychain key. The directory is mode 0700 and the published file is 0600. Each write replaces the sealed file atomically. Storage, clock or authentication errors stop the observer. Use one instance at a time. The app keeps the newest 4,096 events within seven days, pruning on load, writes and a five-minute timer after the first load. Expired rows can remain on disk while closed until history is opened again.

Pause invalidates prior callbacks. Forget removes rows at or after the cutoff. Erase all writes an encrypted empty history and retains the key. These controls do not remove backups, filesystem snapshots or external copies. A missing key prevents reading and editing existing history.

## Design constraints for future sources

- Begin paused. No network inference, screenshots, audio, shell history or input monitoring. No Full Disk Access requirement.
- Enforce exclusions before requesting optional attributes. Drop ambiguous or unsupported contexts. Never use a password detector as permission to read text.
- Browser automation can expose an entire URL in memory. Require separate opt-in. Verify normal mode and a stable window before and after the query. If that cannot be established, skip browser details.
- Resolve approved project roots locally. Ignore symlinks leaving the root, hidden credential folders, environment files, keys and build output. Never open changed source files for analysis.
- Keep aliases and folder bookmarks local. Protect the database with a Keychain-managed key. If the key is unavailable, suspend capture. Proposed initial retention is seven days for events and thirty for derived sessions. Expire detailed claims with their evidence unless the user explicitly saves a journal entry.
- Never send raw payloads to diagnostics, analytics or crash reports. Log only bounded status codes and counters.

## Forget and pause

Pause stops observers, clears pending buffers and persists across restart. Forget first prevents matching data from being read, then removes affected events, summaries, embeddings, caches and saved claims. Rebuild from remaining evidence. Test deletion after restart. Explain limits for device backups and external copies.

## Required synthetic tests

Inject fake secrets into titles, URLs, filenames and unknown payload fields. Assert absence in storage, diagnostics, prompts, caches and exports. Exercise private-window transitions, rapid app switches, sleep, policy revocation, failed storage, late events, and deletion while a model is generating.

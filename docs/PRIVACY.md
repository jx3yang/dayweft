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

### What had focus, and did a control report a change?

Turn on **Focus and text change signals** and press Start. This is independent of the Editors and Terminals interval switches. The app checks the active process against a fixed list and skips idle or unsupported windows. It uses the focused Windows UI Automation element's process ID, password flag and control type. Missing password status, password controls, a mismatched owner or an unknown role yield no context row. Ordinary app category starts, if enabled separately, can still appear.

For approved text fields and documents, the sampler listens for a text change notification for about one second per three-second poll. It verifies the focused element and foreground again before accepting the result. It requests no value, name, keystroke, text range, clipboard data or window title. Unsupported providers, switches during sampling and timeouts can drop observations. Only one worker may be outstanding. Pause invalidates its results even if a native call is still finishing.

History adds only a fixed app category, a fixed role and a change flag to each timestamped context observation. A change can be automated. The flag can reveal that something changed even when an app mislabels a sensitive field. App and control classifications are hints supplied by Windows and the app.

### Was there media playback nearby?

Turn on **Playback state** separately and press Start. This asks Windows for the current media session, including background playback, even when idle. The sampler checks the session's source identifier in memory against a short list. It accepts only playing or paused status from supported players. Unknown sources, errors or timeouts produce no observation. It never requests track information, artwork or audio. Only the generic media player category and state enter history. Playing cannot establish that a person was listening.

Both sources share the protected snapshot and deletion controls below. Memory rebuilds its time groups and summaries directly from remaining observations. Queries and derived results have no separate on-disk index. They remain visible while the app is open until cleared. Pause before **Forget last 15 minutes** or **Erase all activity**. Closing resets both permissions. Neither permission enables browser inspection, screenshots or microphone capture.

### What changed in the project I chose?

On Windows, choosing one folder and pressing Start permits recursive change notifications and limited Git metadata reads while recording. No editor permission is needed. Background processes and sync tools can produce the same changes as interactive work. The selected goal is a user statement. The recorder cannot establish authorship or outcomes.

- Windows supplies relative names in memory. Dayweft checks attributes, filters sensitive names, hidden items, reparse points and common build output, and classifies recognized extensions and manifests. It never opens changed source files. Opaque, per-recording salted identifiers deduplicate file notifications within a sample. A sensitive file with an ordinary name can still contribute to a count.
- The Git check reads at most 512 bytes each from HEAD and, if applicable, a loose local branch ref. It compares valid revision IDs in memory. Unavailable or ambiguous metadata resets the baseline. It skips redirected Git directories, packed-only refs and unsupported names.
- Project rows add a preset label, preset goal, kind, language and count to the existing ID, time and category. Revision rows carry an empty language and count of one. No path, filename, digest, hash, branch, commit text or search query enters history. The Windows picker may have its own state.
- Watcher failure or overflow drops the batch and pauses recording on the next sample. Pause discards pending notifications and revision state. Clear releases the selected folder. Closing forgets the selection. Use Forget or Erase in My activity to delete protected project rows and rebuild the views. All rows share the same retention limits.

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

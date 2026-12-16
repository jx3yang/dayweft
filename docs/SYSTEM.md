# Foreground signal

**Was an editor or terminal in front, and when did that observation stop?**

On macOS, the observer checks the frontmost app when started, on workspace activation changes, on return from interruptions and about every ten seconds. Only exact bundle identifiers for Xcode, VS Code, Cursor, Terminal and iTerm2 map to an active category. This is classification, not app identity verification. It cannot establish typing, command execution, project identity, tests or productivity.

The observer emits only editor, terminal or idle. Idle closes an active interval after five minutes without input, an unrecognized or missing app, an invalid idle reading, display sleep, system sleep or session deactivation. A direct change between supported categories also emits idle first so the preceding interval closes even if the next category is excluded. Idle can mean a gap in coverage. The threshold includes possible reading time. A lock that leaves the display and session active may not trigger a boundary. Sleep and session interruptions must all clear before sampling again.

No Accessibility, Input Monitoring, Screen Recording, Automation or folder access is requested by this observer. The [Quartz elapsed-time API](https://developer.apple.com/documentation/coregraphics/cgeventsource/secondssincelasteventtype(_:eventtype:)) supplies elapsed seconds for keyboard, mouse and scroll activity. The shortest duration drives the idle threshold. Other inputs may go unrecognized. The app does not install an event tap. Bundle identifiers and elapsed values are discarded after classification. No titles, browser details or typed text enter the event.

The caller gates collection and owns timestamps, retention and deletion. Stopping removes listeners and invalidates pending callbacks. There is no local observer history to delete. To forget a period, delete the corresponding records through the storage layer and recompute any derived views. Do not carry an interval across a pause or restart.

For manual Mac testing, use a synthetic account with empty editor and terminal windows. Verify editor, idle, terminal, then a final idle boundary upon switching to an unsupported app. Repeat with inactivity, display sleep, and session switching. Confirm no new transitions after pause or relaunch and inspect for unexpected permission prompts.

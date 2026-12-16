# Working on Dayweft

Read README.md and docs/PLAN.md first. Start at the earliest unfinished milestone. The package has a cross-platform replay and a macOS SwiftUI host. The Windows WPF app shares the synthetic fixtures.

- Keep one native app per platform. Do not introduce extensions, shell hooks, an HTTP listener or a hosted inference dependency.
- Use synthetic events for development. Never inspect personal activity, browser history, private logs or credentials to build fixtures.
- Read docs/PRIVACY.md before changing capture or storage. For each new signal, document the user question it answers, permission needed, allowed fields, failure behavior and deletion path.
- Add privacy and rejection tests alongside new event kinds. Add a grounded positive example and an unsupported counterexample for model behavior.
- Keep prompts versioned. Run the same evaluation cases after prompt or model changes. Never include real user data in prompts checked into this repository.
- Run swift test for Swift changes and dotnet run --project Windows/Checks -c Release on Windows for Windows changes. Report live desktop flows separately from CI tests.
- For Windows UI changes from WSL use `./Scripts/test-windows.sh`. Local mode includes working-tree edits. CI mode checks the pushed commit only. Inspect the run log and window evidence under `.build/desktop-proof/`. Never run destructive UI tests against the normal user profile.

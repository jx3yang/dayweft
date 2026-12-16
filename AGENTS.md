# Working on Dayweft

Read README.md and docs/PLAN.md first. Start at the earliest unfinished milestone. The current repository is a planning scaffold with no build target.

- Keep one native macOS app. Do not introduce extensions, shell hooks, an HTTP listener or a hosted inference dependency.
- Use synthetic events for development. Never inspect personal activity, browser history, private logs or credentials to build fixtures.
- Read docs/PRIVACY.md before changing capture or storage. For each new signal, document the user question it answers, permission needed, allowed fields, failure behavior and deletion path.
- Add privacy and rejection tests alongside new event kinds. Add a grounded positive example and an unsupported counterexample for model behavior.
- Keep prompts versioned. Run the same evaluation cases after prompt or model changes. Never include real user data in prompts checked into this repository.
- Once a Swift package exists, run swift test from its root. Report separately which macOS permission flows were exercised on a real Mac.

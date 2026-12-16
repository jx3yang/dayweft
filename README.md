# Dayweft

Pick up where you left off, with a link from every fact to the observation behind it.

**Offline prototype** · The SwiftUI menu bar app and CLI replay two bundled, synthetic days. They use a deterministic stand-in for a model. They never observe your Mac, read your projects, request permissions or contact a server.

## Try it

Use Swift 5.9 or later from the package root. On macOS 13 or later, launch the menu bar app and click the stacked squares icon.

```sh
swift run Dayweft
```

Select **Project switch**. A Go file changed in Orbit at 11:58 PM. Click that fact to highlight its source in the timeline. Use the minus button on that row to hide it. The answer switches to Atlas, the last remaining project with evidence. **Reset demo** restores the sample. Switching scenarios also resets the demo. Nothing is written to an activity database.

Run the same example on Linux or macOS from a terminal.

```sh
swift run dayweft-replay
swift run dayweft-replay --switching
swift run dayweft-replay --switching --forget e4
swift test
```

## How the answer works

1. Decode only known event shapes. Use the sample clock and time zone to find the preceding local calendar day.
2. Select the latest project with evidence. If two projects tie at the latest instant, leave the project unknown.
3. Pass up to 64 recent observations from that project to the fixture model. Keep names and unrelated activity outside the model input.
4. Check each claim against the cited observation. Show the timeline even if the proposal fails. Terminal focus cannot tell us whether tests passed. A revision change alone cannot establish that you committed anything.

The [delivery plan](docs/PLAN.md) covers future capture and local inference. See the [architecture](docs/ARCHITECTURE.md), [privacy requirements](docs/PRIVACY.md) and [agent guide](AGENTS.md) before adding observers.

## Directory map

| Path | Responsibility |
| --- | --- |
| Sources/DayweftApp | SwiftUI lifecycle, menu bar, permissions and dependency setup |
| Sources/ReplayCLI | Terminal demo using the same core as the app |
| Sources/Events | Versioned event types and approved values |
| Sources/Privacy | Capture policy, consent, validation and pause state |
| Sources/Observers | Native system, Accessibility, project and browser signals |
| Sources/Sessions | Time intervals, idle gaps, deduplication and attribution |
| Sources/Storage | Local database, migrations, retention and deletion |
| Sources/Intelligence | Local inference, evidence retrieval and claim validation |
| Sources/Features | Resume, Timeline, Recall and Privacy Controls |
| Prompts | Versioned model instructions |
| Evals | Synthetic scenarios and expected facts |
| Tests | Swift regression tests grouped by behavior |

Keep Dayweft separate from Diary Scribe. No previous logs are imported.

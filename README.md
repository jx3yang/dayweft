# Dayweft

A private macOS app that helps you pick up where you left off.

> **Where did I leave off yesterday?**  
> Two Swift files changed in Atlas. The checked-out revision changed at 4:18 PM. I can't tell whether the tests passed.  
> [View the supporting events](Evals/Fixtures/resume.json)

This is a design and directory scaffold. There is no executable yet. The example is synthetic.

Dayweft is a working name. The weft is the thread woven across a loom. Here, the threads are the small signs of work scattered across apps. Other candidates are **Dayfold** for a journal and **Lastleaf** for returning to your place.

## Product

One menu bar app, no extensions, shell hooks, or local web server. Start with an inspectable timeline. Use on-device models to connect related sessions, answer questions with evidence, and draft a diary the user can correct. Keep the timeline usable with every model offline.

## Start here

1. Read the [delivery plan](docs/PLAN.md) and [data flow](docs/ARCHITECTURE.md).
2. Review the [capture rules](docs/PRIVACY.md) before adding any observer.
3. Build the first slice against the [example events](Evals/Fixtures/resume.json), [model instructions](Prompts/resume.md), and [expected claims](Evals/Expectations/resume.json).
4. Follow [AGENTS.md](AGENTS.md) when working with coding agents.

## Directory map

| Path | Responsibility |
| --- | --- |
| Sources/DayweftApp | SwiftUI lifecycle, menu bar, permissions and dependency setup |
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

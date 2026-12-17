# Dayweft

Pick up where you left off, with a link from every fact to the observation behind it.

![Windows walkthrough showing memory search, visual topic review, checkpoints, next steps and deletion](docs/dayweft.gif)

[Watch the vision demo](docs/vision.gif) · [Try the interactive sample](docs/demo.html) · [How the demo stays current](docs/WINDOWS.md#readme-walkthrough)

**Windows and macOS previews** · Start with two synthetic days or opt into a private timeline of editor and terminal activity. The app launches paused and has no network client. Resume uses a deterministic model substitute on synthetic data. Live activity has its own observation-based recap.

## Windows

[Download from Windows builds](https://github.com/jx3yang/dayweft/actions/workflows/windows.yml) · [Setup and privacy guide](docs/WINDOWS.md)

Extract the entire **Dayweft-Windows-x64** artifact and open **Dayweft.exe**. No separate runtime is needed. Open **My activity** to choose editors and terminals, including Windows Terminal with WSL. Minimize to the notification area. Closing the window quits. The unsigned preview uses Windows account protection for history and manual Recall filters.

**Pick up where you left off.** While paused, open **Save** to write a checkpoint and an optional next step. Ask **Memory** `What should I do next?` after a restart. The latest 256 checkpoints survive the seven-day observation window. Choose **Today** or **Yesterday** for a recap with supporting observations.

### Describe a screenshot with local Qwen

[Install the optional Windows pack](docs/WINDOWS.md#local-qwen-image-summaries), then open **Demo → Try vision → Summarize sample**. To try your own non-sensitive screenshot, choose **Save → Summarize PNG**. Dayweft screens the image with local OCR before Qwen3-VL-2B generates a short description. Check the result for mistakes. Summaries stay out of Memory.

![Dayweft running Qwen locally on Windows. A build log and flight search get generated descriptions. A password label blocks the third request.](docs/qwen.gif)

On a [hosted Windows CPU](https://github.com/jx3yang/dayweft/actions/runs/50174395617), the build log took 26.9 seconds and the flight search took 24.9 seconds, including OCR and starting the model. The flight summary repeated city names despite instructions to omit names. Only use images you are comfortable showing to the model.

**Can it read the graph itself?** We gave the local model two charts with identical labels and reversed the line. It described the direction correctly in both. These are real [WSL CPU results](Evals/Vision/README.md) from the helper, using synthetic inputs.

![Two weekly traffic charts with the same labels. Qwen describes the first as increasing and the second as decreasing.](docs/vision-charts.gif)

### How vision works

The sample image never says **GitHub Actions**. Dayweft reads the pixels locally, matches words like `GitHub`, `workflow` and `runner`, and suggests the topic. Add a `Password` label to the same image and it withholds the suggestion.

![Vision demo showing the source image, matched words highlighted in yellow, the suggested topic, a blocked example and a confirmed label in Memory](docs/vision.gif)

Open **Demo → Try vision** on Windows to step through **Input image → OCR matches → Topic**. These synthetic examples stay out of Memory. The last two frames show a separate window reviewed in **Save**.

**Review one visual topic.** Choose a non-sensitive image or arm **Ctrl + Alt + F8** for one supported editor or Word window. Local English OCR suggests a preset topic such as GitHub Actions. Only a label you confirm enters history. The full image is processed in memory, so [read the limits before use](docs/WINDOWS.md#review-a-visual-topic).

### More Windows features

**No folder required.** In **My activity**, opt into focused controls and text change notifications or media playback state. Open **Memory** and try `editing today` or `spreadsheet grid yesterday`. Each result shows the timestamped observations behind it. The recorder skips password controls and never requests field values or media titles. [See coverage and limitations](docs/WINDOWS.md#remember-activity-without-choosing-a-folder).

Try the [offline walkthrough](docs/demo.html) by downloading and opening the HTML file. It uses synthetic data. Explore an approved visual topic and try a next-step search.

For more context, open **Projects**, choose one local folder and pick a label and optional goal. Start recording in **My activity**. Search for `Atlas debugging test` to find changes to test files under that label and goal. Dayweft can also detect a change in Git revision. Project monitoring never opens source files. Visual review is a separate manual action. There is no microphone recording.

[Test from WSL](docs/WINDOWS.md#test-the-packaged-app-from-wsl) with `./Scripts/test-windows.sh`. The driver operates the published app through Windows UI Automation, exercises foreground sampling with an isolated helper window and verifies persistence and deletion across three launches.

## macOS

Use Swift 5.9 or later from the package root. On macOS 13 or later, launch the menu bar app and click the stacked squares icon.

```sh
swift run Dayweft
```

For a local menu bar app bundle, run `Scripts/package-macos.sh` on a Mac. It creates an ad hoc signed preview in `.build/Dayweft.zip` for the build machine’s architecture. This developer preview has no Developer ID signature or notarization. Rebuild from source on your own Mac for local testing.

### My activity

Open **My activity**, select Editors or Terminals, then choose **Start recording**. Keychain may ask for access. The menu bar icon changes while recording. Switch to a supported app, return to Dayweft, and inspect the timestamped rows. Pause before changing categories or deleting history. Restarting always clears consent.

Only a category, timestamp and random ID are saved. The observer recognizes Xcode, VS Code, Cursor, Terminal and iTerm2. It discards app identifiers and ignores titles, commands, paths and browser content. An end marker can mean an app switch, idle time or interrupted coverage. See [signal limitations](docs/SYSTEM.md) and [storage and deletion](docs/PRIVACY.md).

### Recall

Choose a filter for the last editor or terminal start, all recent starts, today or yesterday. Each view lists its evidence. With the macOS 26 SDK and an available Apple on-device language model, you can also ask a short question like “When was my last editor session?” The model only receives the question and suggests one of five filters. Check the displayed filter before interpreting the results. Dates, counts and times come from code. Unrecognized responses show no answer. All filters work without a model.

### Synthetic demo

Select **Project switch**. A Go file changed in Orbit at 11:58 PM. Click that fact to highlight its source in the timeline. Use the minus button on that row to hide it. The answer switches to Atlas, the last remaining project with evidence. **Reset demo** restores the sample. Switching scenarios also resets the demo. Demo actions do not change the live timeline. Switching views does not pause an active recording.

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
| Windows | WPF desktop and tray app, protected storage and Windows checks |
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

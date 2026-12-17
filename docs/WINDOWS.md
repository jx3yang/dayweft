# Dayweft for Windows

## Get the preview

1. Open the latest successful [Windows build](https://github.com/jx3yang/dayweft/actions/workflows/windows.yml). Sign in to GitHub to download the **Dayweft-Windows-x64** artifact.
2. Extract the whole ZIP to a folder you control. Open **Dayweft.exe** from that folder. Keep its supporting files together.
3. The app opens on the synthetic demo with recording paused. Try **Project switch** and click the Go file change. Hide the highlighted row to see the answer change from Orbit to Atlas.

This is an unsigned x64 desktop preview targeting Windows 10 version 2004 or later with the .NET runtime included. There is no installer, startup registration, background service or administrator requirement. If your PC requires signed software, follow your organization's policy.

## Record only what you choose

Open **My activity**. Enable any combination of focus signals, playback, Editors and Terminals, then choose **Start recording**. Minimize to keep Dayweft in the notification area. Click the tray icon to return or right-click to pause or quit. Closing the window quits. Each launch starts paused.

### Remember activity without choosing a folder

**Focus and text change signals** records the kind of control in focus. Supported processes include the editors below, Notepad, Word, Excel, PowerPoint, File Explorer folder windows, VLC and Windows Media Player. Examples include a document, a spreadsheet grid or a file list. A brief change notification from an eligible document or text field can add “Text changed” without exposing the text. Some apps provide incomplete accessibility support. Changes between samples can be missed.

**Playback state** checks the current Windows media session for recognized Spotify, Windows player and VLC identifiers. Coverage varies by player version. This switch can record background playback even while another app has focus. No song names, track positions or audio are requested.

Open **Memory** to search nearby evidence together. Try `Where did I leave off?`, `editing today`, `spreadsheet grid yesterday`, `playback playing` or `Atlas editor tests`. The dropdown switches between matching time ranges. Click Clear to reset the query. Queries use local word matching, a small synonym list and local calendar dates. They do not go to a model.

Each group spans up to 30 minutes. A gap over ten minutes, local midnight or a change in project label or goal starts a new group. Terms can match separate rows in a group. A nearby file change cannot identify what was in the editor. “Editing” requires a text change notification, which can also come from software. A query about passing tests needs evidence the app does not collect.

### Editor and terminal intervals

The separate Editors and Terminals switches record category starts and ends.

| Category | Recognized processes |
| --- | --- |
| Editor | VS Code, Visual Studio, Cursor, Notepad++, Rider (rider64) |
| Terminal | Windows Terminal, WezTerm, Alacritty, mintty |

For WSL inside Windows Terminal, Dayweft sees the terminal category. It cannot identify a distribution, command or repository. Process names are hints. Unsupported or inaccessible apps end coverage. A switch within one category can look like a single interval. Polling every three seconds can miss short changes. Five minutes without input ends the interval. Session switches, suspend and resume notifications pause observation. Resume recording explicitly.

**Recall** lists matching starts and the most recent one. Filters use local dates and exclude end markers. They cannot establish how long you worked, whether a test passed or which file was open. Apple model routing is macOS-only. Windows uses manual filters.

## Remember project work

1. While paused, open **Projects** and choose one local project folder. A checkout at `/mnt/c/work/example` in WSL maps to `C:\work\example`. UNC shares including `\\wsl.localhost`, network drives and linked folders are unsupported.
2. Pick a label such as **Atlas** and an optional goal such as **Debugging**. Keep labels distinct across folders. Dayweft forgets folder selections on exit, so reuse the same label for the same project next time.
3. Open **My activity**, review the selection and press **Start recording**. Leave both app categories off to record project changes alone. Background writes count even while idle. Pause before changing the folder or goal.
4. In **Projects**, search for `atlas debugging test`. Each word must appear in the same row. The recap shows the newest match and which areas changed under that label and goal among matches in the preceding 30 minutes. Clear the query to see all evidence.

Each three-second sample groups distinct recognized files by language and type. Saving a file again in another sample can count it again. Creates, writes and rename destinations can register. Deletes and pending changes at pause are omitted. Test classification uses naming conventions. A test file change provides no pass or fail result. A Git revision change can come from a checkout, reset, pull or commit. See [capture rules](PRIVACY.md) for limitations.

**Clear** removes the folder selection and leaves existing history intact. Use the deletion controls in **My activity** to remove rows.

## Save a checkpoint

Pause recording and open **Save**. Enter a note and optional next step, each up to 120 characters. Save explicitly before switching tabs or minimizing. Keep private information out of both fields. Some common secret patterns are blocked but a detector can miss sensitive text.

**Memory → Next steps** or `What should I do next?` finds the next steps you wrote. **Checkpoints** includes older saved notes. **Today** and **Yesterday** group evidence by local date, including app categories, projects, topics, the last checkpoint and the most recently recorded next step that day. These shortcuts use local search rules. A saved next step can become outdated.

## Local Qwen image summaries

The optional CPU pack adds one-sentence previews to **Demo → Try vision** and **Save**. It uses [Qwen3-VL-2B-Instruct](https://huggingface.co/Qwen/Qwen3-VL-2B-Instruct-GGUF) with 4-bit weights and an 8-bit vision projector. Use x64 Windows with AVX2. Set aside about 1.6 GB for weights and additional memory for inference. OCR and the rest of Dayweft work without the pack.

1. Close Dayweft. Download **Dayweft-Qwen-x64** from a successful [Windows Qwen run](https://github.com/jx3yang/dayweft/actions/workflows/qwen.yml). Extract it into a folder named `qwen` beside `Dayweft.exe`. Check that `qwen\dayweft-qwen.exe` exists.
2. Open PowerShell in the directory containing `Dayweft.exe`. Review and run the included setup script if your machine permits it. This explicit download verifies the SHA-256 hashes of both pinned files.

   ```powershell
   .\qwen\install-qwen-model.ps1 -Destination .\qwen
   ```

3. Open Dayweft. Choose **Demo → Try vision → Summarize sample**. Compare Build log, Flights and Private field. The model sees the original sample without the yellow annotations. Each request starts a fresh process. **Cancel** stops a pending preview. **Clear** dismisses an answer.
4. For your own image, choose **Save → Summarize PNG**. Use a non-sensitive local PNG with legible English text. [Read the privacy limits](PRIVACY.md#what-does-this-one-image-show) before choosing a file. The preview is temporary. **Save topic** remains a separate OCR action.

Close Dayweft and remove its `qwen` directory to uninstall the pack. A missing pack produces setup guidance. If a preview is skipped, check that the input is a single PNG under 16 MiB, 16–4096 pixels per side and at most 12 megapixels. Low OCR confidence or potentially sensitive text can also block a preview. The app drops rejected responses and times out after three minutes. There is no cloud fallback.

### Reproduce the Qwen benchmark

With Git, CMake, Visual Studio C++ build tools and the .NET 10 SDK, run these commands from the repository root in PowerShell. The helper builds the pinned llama.cpp image reader with a patch for one in-memory PNG. The test uses the published app in an isolated profile. Only use synthetic inputs for test runs.

```powershell
dotnet publish Windows/Dayweft -c Release -r win-x64 --self-contained true -o .build/qwen-test
./Scripts/build-qwen.ps1 -Destination .build/qwen-test/qwen
./Scripts/install-qwen-model.ps1 -Destination .build/qwen-test/qwen
$env:DAYWEFT_TEST_QWEN = '1'
$env:DAYWEFT_PROOF_DIR = "$PWD/.build/qwen-proof"
try {
    dotnet run --project Windows/DesktopTests -c Release -- "$PWD/.build/qwen-test/Dayweft.exe"
} finally {
    Remove-Item Env:DAYWEFT_TEST_QWEN, Env:DAYWEFT_PROOF_DIR
}
```

The [versioned prompt](../Prompts/vision-v1.txt) asks for one short sentence. The Windows job measures each cold request from UI invocation through OCR, model loading, generation and rendering. It checks for visible evidence in the build log and flight sample and rejection of a password label. See **Dayweft-Qwen-benchmark** in the workflow for the log and app screenshots. These examples are smoke tests. They cannot establish accuracy on your desktop or guarantee that every secret will be detected.

## Try the vision demo

[Watch the vision walkthrough](vision.gif) or open **Demo → Try vision** in the Windows app. You can leave recording paused. No files, shortcuts or screen access are needed. The app draws each sample as an image and runs the same English OCR and topic classifier as **Save**.

Select **Input image**, **OCR matches** and **Topic** to replay the explanation. Yellow highlights mark predefined terms matched in the recognized text. The app draws them on a copy of the sample after recognition. They show which terms contributed to the suggestion, without displaying the full OCR transcript.

| Sample | Expected result | What to notice |
| --- | --- | --- |
| Build log | GitHub Actions | Workflow and runner terms suggest a topic. A successful build cannot be inferred. |
| Private field | No safe topic recognized | The same image now includes the word “Password”. There is no credential in the sample. |
| Flights | Trip planning | Departure, arrival and layover support travel context. There is no evidence of a purchase. |
| Too vague | No safe topic recognized | Generic headings are insufficient to identify a topic. |

Only the four synthetic inputs run in this demo. No result enters history. The last two frames of the walkthrough show a separate **Save** action with a synthetic editor window and the approved label in **Memory** after restart. Recognition is limited to predefined topics. A missed sensitive cue is possible, so keep real secrets away from visual review.

## Review a visual topic

While paused, open **Save**. Choose one source.

- **Choose image** reads one local PNG or JPEG up to 16 MiB, 4,096 pixels per side and 12 million pixels total. The original file stays where it was. Remote, linked, offline and unsupported files are skipped.
- **Arm window shortcut** registers Ctrl + Alt + F8 for up to 30 seconds. Switch to a supported editor or Word, focus the document and press the shortcut once. This asks the foreground window to render its entire client area, including other panes. Make sure *everything* in the window is safe to process. The window must be visible with a supported non-password field or document in focus. Browsers, terminals, password dialogs and unsupported controls are excluded from this shortcut. Some editors or graphics surfaces may not render successfully.

Review the suggestion. **Save topic** adds its label with the time of approval. **Discard** cancels or drops the result. Changing tabs, minimizing, locking or closing discards the preview. Neither option activates continuous visual monitoring.

English [Tesseract](https://www.nuget.org/packages/Tesseract/5.2.0) and its [recognition model](https://github.com/tesseract-ocr/tessdata_fast) ship with the app. Recognition runs on the CPU. A local classifier looks for multiple matching cues from [12 supported topics](../Windows/Dayweft/VisualFact.cs). An unsupported or sensitive image can yield no result. The recognizer can miss secrets or suggest an incorrect topic. Use only non-sensitive content. A saved topic establishes neither authorship nor task completion.

## Local data

- Each live row holds a random ID, a UTC timestamp and a category. Project rows add the label, goal, language, type and count. Context rows add a coarse app category, role or playback state and a text change flag. Visual rows hold one confirmed topic. Checkpoint rows contain the note and next step you enter. No raw OCR or image is written into the history.
- The app protects the snapshot at `%LOCALAPPDATA%\Dayweft\activity.v1` with Windows DPAPI for the current user. Other code running under your Windows account can potentially decrypt it. History is separate from the Mac. There is no sync.
- The limit for observations and approved visual topics is 4,096 events or seven days, whichever comes first. The latest 256 manual checkpoints have no time expiry. The 257th replaces the oldest. Pruning runs on load, write and every five minutes after history opens. Closed apps cannot prune.
- While paused in **My activity**, select a checkpoint or topic and choose **Remove selected**. **Forget last 15 minutes** and **Erase all activity** also apply to checkpoints and topics. Deletion replaces the snapshot and refreshes Recall. Backups and crash leftovers can persist. If the file cannot be decrypted, recording stays off. The app does not overwrite unreadable history.
- To remove everything, quit the app, remove the extracted preview folder and remove the Dayweft folder under Local App Data if you also want to discard its history.

## Build from the repository

Use the .NET 10 SDK on Windows. From the repository root run the following in PowerShell.

```powershell
dotnet run --project Windows/Checks -c Release
dotnet run --project Windows/Dayweft -c Release
dotnet publish Windows/Dayweft -c Release -r win-x64 --self-contained true -o .build/windows
```

## Test the packaged app from WSL

Run this from the repository root in WSL.

```bash
./Scripts/test-windows.sh
```

The command chooses a local desktop when Windows interop, an interactive PowerShell session with script execution permitted, and the Windows .NET 10 SDK are available. Otherwise it starts the Windows workflow on GitHub. A local test failure is reported directly. It does not trigger a remote retry.

| Mode | What is tested | Requirements |
| --- | --- | --- |
| `--local` | Your working tree, including edits | Windows prerequisites above. Allow the two test windows to take focus. |
| `--ci` | The pushed commit for your checked-out branch | Python 3, GitHub CLI signed in with Actions access, a github.com origin and the workflow on the default branch |

Local runs stage only app and driver source files and bundled sample inputs in a temporary Windows directory. They publish a self-contained x64 preview, run the external driver and remove the staging directory. From Windows PowerShell you can also run `./Scripts/test-windows-local.ps1 -Repo "$PWD"`. The driver requires an unlocked interactive desktop.

CI mode checks the remote commit, submits a unique run ID and waits for that run. It does not commit, push, or upload local edits. The launcher uses the current GitHub CLI login to call the GitHub API. The exit code reflects the outcome. CI also automatically runs the desktop test for changes to Windows code, replay fixtures, the launcher or the workflow.

### What the test actually exercises

The driver runs outside the published application, with no reference to its code. Windows UI Automation locates controls inside the launched process. The driver opens the app three times.

1. Check the paused state. Select Project switch, follow a citation, hide its row and reset. Check that recording requires explicit category consent.
2. Enable Editors and focus sampling. Verify a synthetic password control contributes no field metadata. Start a fresh recording with a synthetic project. Focus a text box, simulate edits and check that the control reports changes without disclosing its text. Test combined memory queries, project evidence and app filters. Save a synthetic checkpoint, reject a password field and a sensitive image, recognize a synthetic PNG, discard the preview and approve a synthetic window topic. Quit.
3. Relaunch paused and verify the entry survived. Invoke erase and accept the native confirmation dialog. Quit again.
4. Open a third time, verify empty history and quit cleanly.

Each run uses a unique test profile with its own mutex and DPAPI-protected history under `%TEMP%\Dayweft-DesktopTests`. The driver checks the test ID on the window before interacting with it. Only the helper process counts as an editor. Other process names and real idle input are ignored in this mode. The driver removes the temporary profile on exit.

When available, window-only images of the isolated demo, Memory, Projects and Recall views are saved under `.build/desktop-proof/`. The driver never takes a screenshot of the whole desktop. CI retains the log and available PNGs in **Dayweft-desktop-proof** for seven days. The launcher downloads them into a run-specific directory. The log includes two point-in-time working-set and cumulative CPU readings. These are diagnostics, not a performance benchmark.

The test profile triggers the window review directly on the isolated helper. The production shortcut, file picker and actual third-party windows still need hands-on verification. Real media sessions are disabled in the test profile. Player support, third-party control support, real editor and terminal recognition, long idle periods, tray interactions, session lock and machine sleep still need separate hands-on testing.

## README walkthrough

The [chart experiment](../Evals/Vision/README.md) has a dedicated script that reruns inference and checks its wording before updating the GIF. The Windows Qwen workflow separately refreshes the in-app Qwen walkthrough from a successful benchmark when the tested code is current. Its frames show only built-in samples. To reproduce the walkthrough, extract **Dayweft-Qwen-benchmark** and run `./Scripts/render-demo.sh desktop-proof qwen.gif qwen`.


Every push to `main` runs the Windows workflow. Once the desktop tests pass, the tour job builds the main walkthrough and a separate vision GIF from isolated Dayweft window renders. The sample uses synthetic activity. The driver never captures the whole desktop. Pull requests that run the Windows workflow produce a preview artifact only.

The publish job commits the [main](dayweft.gif) and [vision](vision.gif) GIFs directly to `main` when the rendered file changes and the tested commit is still the branch tip. A failed test or missing frame leaves the previous tour in place. GIF-only pushes are excluded from the Windows workflow. Pull the latest `main` before pushing more changes if the bot has added a refresh commit.

To preview the animation locally on Linux, install ImageMagick and DejaVu Sans. After the [desktop test](#test-the-packaged-app-from-wsl), run the following command with `RUN_ID` set to the numeric GitHub Actions run ID.

```bash
./Scripts/render-demo.sh .build/desktop-proof/"$RUN_ID" .build/dayweft.gif
./Scripts/render-demo.sh .build/desktop-proof/"$RUN_ID" .build/vision.gif vision
```

When the walkthrough changes, keep the driver’s named frames, the evidence download list and the captions in `Scripts/render-demo.sh` in sync.

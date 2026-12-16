# Dayweft for Windows

## Get the preview

1. Open the latest successful [Windows build](https://github.com/jx3yang/dayweft/actions/workflows/windows.yml). Sign in to GitHub to download the **Dayweft-Windows-x64** artifact.
2. Extract the whole ZIP to a folder you control. Open **Dayweft.exe** from that folder. Keep its supporting files together.
3. The app opens on the synthetic demo with recording paused. Try **Project switch** and click the Go file change. Hide the highlighted row to see the answer change from Orbit to Atlas.

This is an unsigned x64 desktop preview with the .NET runtime included. There is no installer, startup registration, background service or administrator requirement. If your PC requires signed software, follow your organization's policy.

## Record only what you choose

Open **My activity**. Select Editors, Terminals or both, then choose **Start recording**. Minimize to keep Dayweft in the notification area. Click the tray icon to return or right-click to pause or quit. Closing the window quits. Each launch starts paused.

The recorder asks which category is in front, and when that observation ends.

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

## Local data

- Each live row holds a random ID, a UTC timestamp and a category. Project rows add the label, goal, language, type and count. Neither process names nor elapsed idle times are stored. No window titles, key events, screenshots, URLs, paths or command history are saved.
- The app protects the snapshot at `%LOCALAPPDATA%\Dayweft\activity.v1` with Windows DPAPI for the current user. Other code running under your Windows account can potentially decrypt it. History is separate from the Mac. There is no sync.
- The limit is 4,096 events or seven days, whichever comes first. Pruning runs on load, write and every five minutes after history opens. Closed apps cannot prune.
- Pause to **Forget last 15 minutes** or **Erase all activity**. Deletion replaces the snapshot and refreshes Recall. Backups and crash leftovers can persist. If the file cannot be decrypted, recording stays off. The app does not overwrite unreadable history.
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
2. Choose Editors and start recording. Activate a real helper window and wait for Dayweft's normal three-second foreground poll. Pause, then check both terminal and editor filters. Quit.
3. Relaunch paused and verify the entry survived. Invoke erase and accept the native confirmation dialog. Quit again.
4. Open a third time, verify empty history and quit cleanly.

Each run uses a unique test profile with its own mutex and DPAPI-protected history under `%TEMP%\Dayweft-DesktopTests`. The driver checks the test ID on the window before interacting with it. Only the helper process counts as an editor. Other process names and real idle input are ignored in this mode. The driver removes the temporary profile on exit.

When available, window-only images of the isolated demo, Projects and Recall views are saved under `.build/desktop-proof/`. The driver never takes a screenshot of the whole desktop. CI retains the log and available PNGs in **Dayweft-desktop-proof** for seven days. The launcher downloads them into a run-specific directory. The log includes two point-in-time working-set and cumulative CPU readings. These are diagnostics, not a performance benchmark.

Real editor and terminal recognition, long idle periods, tray interactions, session lock and machine sleep still need separate hands-on testing.

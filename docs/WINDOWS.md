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

## Local data

- Each live row holds a random ID, a UTC timestamp and a category. Neither process names nor elapsed idle times are stored. No window titles, key events, screenshots, URLs, paths or command history are collected.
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

The checks use synthetic observations and a disposable folder. CI also launches the published application paused and checks for clean shutdown. A desktop smoke test should cover minimize/restore, Windows Terminal and editor switches, idle timeout, lock/unlock, suspend/resume and deletion across relaunches.

# Flot Desktop

Flot Desktop is a native Windows to-do widget that stays out of the way. It rests as a small icon at the top of the screen, expands into your task list on hover, and folds back when you move away. No browser, account, or internet connection is required.

## Features

- Hover to view your tasks, or click the expanded header to pin the list.
- Organize tasks by category, including meetings, and add an optional project label.
- Add an optional date and time. For a new task, `12/8` means December 8 of the current year.
- Mark tasks complete and undo the most recent completion. The editor stays open when the pointer leaves.

## Build and run

**Requirements:** 64-bit Windows 10 or 11 with .NET Framework 4.x.

From the repository directory, run this in PowerShell:

```powershell
.\build.ps1
.\out\Flot.exe
```

Hover over the icon to open the list. Click **+** to add a task, click an existing task to edit it, or right-click the widget to exit.

The current app interface is in Simplified Chinese. Tasks are stored locally for the current Windows user in `%LOCALAPPDATA%\FlotDesk\todos.json`; the file is not distributed with the app.

## Run the self-test

Pass `--verify` and the full path to an empty test folder. The app writes the test result to `verification.txt`. Use a separate folder from your real task data.

## License

[MIT](LICENSE) · Copyright © 2026 chenhq411

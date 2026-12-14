# outbox_task_ScrollShot

Project: ScrollShot
Cycle: 1 (structure and tray)
Status: **success**
Branch: `scrollshot/cycle-1` (pushed to origin, not merged into `main`)
Commit (code): `1106ade`. The commit that adds this report follows it on the same branch.

## What was done
- `projects/ScrollShot/ScrollShot.sln` with `src/ScrollShot.App` (WPF, net8.0-windows, x64), `src/ScrollShot.Core` (net8.0) and `tests/ScrollShot.Tests` (xUnit, net8.0).
- Tray icon (`NotifyIcon`) with the menu Settings and Exit.
- Global hotkey via `RegisterHotKey`. The combo is read from `%APPDATA%\ScrollShot\settings.json` (`"Hotkey": "Ctrl+Shift+S"`). The file is seeded with that default only if it is missing; the app code does not hardcode a combo.
- No main window at startup (`StartupUri` removed, `ShutdownMode=OnExplicitShutdown`).
- If registration fails, or the combo string is invalid, a tray balloon notification is shown and the app keeps running.
- A combo press writes one line to `%APPDATA%\ScrollShot\scrollshot.log` and does nothing else.

## How
- `Core`: `HotkeyCombo` (parser/formatter for strings like `Ctrl+Shift+S`, `Alt+F12`; at least one modifier required) and `AppSettings` (JSON load/save; a corrupt file falls back to defaults).
- `App`: `GlobalHotkey` registers on a message-only `HwndSource` window, so no visible window exists. `MOD_NOREPEAT` is set. `AppLog` writes events only, never screen content.
- `UseWindowsForms` is enabled in the App project solely for `NotifyIcon`.
- `Directory.Build.props` disables SourceLink / source-control queries. This repo uses git `objectformat=sha256`, which the .NET 8 SDK Git task cannot read, so `dotnet build` failed without it.
- Guard notes: no network code, no screen capture, nothing written to disk apart from settings and the event log.

## Build result
- `dotnet build` (ScrollShot.sln, Debug): succeeded, 0 warnings, 0 errors, on Windows 10 x64 with SDK 8.0.428.
- `dotnet test`: 8 passed, 0 failed (hotkey parsing and settings round-trip).
- Smoke run: the app started, stayed alive, had no main window (`MainWindowHandle` = 0), and logged `Hotkey registered: Ctrl+Shift+S`. The process was then stopped.

## Open issues
- The "Settings" menu item opens `settings.json` in the default editor. The Settings window is planned for cycle 4.
- The hotkey was not physically pressed in the smoke run. The press-writes-a-log-line path is implemented, but the on-screen check is requires verification (требуется проверка).
- The conflict notification path (registration failure) was not exercised in a live run (requires verification).
- Tray icon is the stock system application icon (placeholder).
- Cloud builds of WPF were not tried; this cycle was built locally on Windows.
- Untracked `prompts/` in the repo was left alone and not committed.

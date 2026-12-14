# inbox_task_ScrollShot

Status: new
Project: ScrollShot
Spec: `tasks/preview_task_ScrollShot.md`
Location: `projects/ScrollShot/` (inside ai_db)
Work branch: `scrollshot/cycle-N` (push here, never to `main`)
Cycle 1 is merged into `main` (commit `2254f2a`). Start each new cycle from `main`.
Mode: mid. Builder orchestrates. Builder and guard review every report.

Build and test on Windows 10 x64. Cloud sessions may not be able to build WPF (requires verification). If a cycle cannot build in the cloud, commit the code and state it in the outbox report.

## Cycle 1: structure and tray
Goal: solution builds on Windows. Tray icon with menu (Settings, Exit). Global hotkey registered and configurable.

Steps:
1. Create `projects/ScrollShot/ScrollShot.sln` with projects `src/ScrollShot.App` (WPF), `src/ScrollShot.Core`, `tests/ScrollShot.Tests`. Target .NET 8.
2. Tray icon (NotifyIcon) with menu: Settings, Exit.
3. Register the global hotkey with RegisterHotKey. The combo is read from a settings file. Do not hardcode it.
4. No main window at startup.
5. If hotkey registration fails (conflict), show a tray notification and keep running.

Acceptance:
- `dotnet build` succeeds.
- The app starts into the tray with no window.
- A combo press writes a log line only.

## Cycle 2: area selection, frames, overlays
Goal: capture mode per spec items 1–5, 7–9. Stitching comes in cycle 3.

Steps:
0. Hotkey parser: accept a single key (F9) in addition to modifier combinations. Default in settings: `"Hotkey": "F9"`. Update the parser tests.
1. F9 held shows a dim layer. The layer is excluded from captures.
2. LMB held: draw the rectangle. It can be adjusted in any direction.
3. While LMB is held, each wheel step captures one frame of the rectangle. Keep frames in memory.
4. The 5th frame stops capture and shows a green frame at the monitor edges. The green frame is excluded from captures.
5. Wheel without LMB held does not capture.

Acceptance:
- Exactly 5 frames at the limit.
- Overlays do not appear in the captured frames (test).
- F9 held activates the mode. Releasing F9 ends it.
- Pressing LMB again while F9 is held starts a new capture.

## Cycle 3: stitching and tests
Goal: stitch frames vertically with overlap detection.

Steps:
1. Implement stitching in `ScrollShot.Core`: find the overlap between consecutive frames.
2. Start with exact row matching. Add row hashing if needed.
3. Unit tests for: overlap detection, sticky headers, repeated content, DPI scaling.

Acceptance:
- Unit tests pass.
- Stitching of 5 synthetic frames produces the expected height.

## Cycle 4: clipboard, settings, finalize
Goal: complete the flow end to end.

Steps:
1. Releasing LMB copies the stitched result to the clipboard (`Clipboard.SetImage`).
2. Releasing the combo ends capture mode.
3. Tray notification when the copy succeeds.
4. Settings window: combo, frame limit fixed at 5 for now.

Acceptance:
- Full flow works on Windows 10 x64.
- Result pastes into a browser or document.

## Guard notes (proposed, for review on cycle 1)
- Screenshots may contain passwords or personal data. Keep frames in memory only. Do not write them to disk. Clear them after the clipboard copy.
- The app needs no network access. It must not send data anywhere.
- Handle hotkey registration failure without crashing.

## Expected output
Each cycle writes `tasks/outbox_task_ScrollShot.md` (English): what was done, how, status, branch and commit.

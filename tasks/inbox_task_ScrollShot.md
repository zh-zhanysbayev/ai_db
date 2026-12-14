# inbox_task_ScrollShot

Status: new
Project: ScrollShot
Spec: `tasks/preview_task_ScrollShot.md`
Location: `projects/ScrollShot/` (inside ai_db)
Work branch: `scrollshot/cycle-N` (push here, never to `main`)
Cycle 1 is merged into `main` (commit `2254f2a`). Cycle 2 is on `scrollshot/cycle-2` (commit `82ddf07`), not yet merged. Cycle 3 starts from `scrollshot/cycle-2`. Merge into `main` only after the owner's live test.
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

## Cycle 3: stitching, frame selection, clipboard
Base: `scrollshot/cycle-2`. Work branch: `scrollshot/cycle-3`. Read the task files from `main` (`git show main:tasks/...`). The cycle 2 branch has older task files.
Goal: stitch frames into one image, copy it to the clipboard, and count the limit in screens.

Steps:
1. Keep grabbing on every wheel step, as in cycle 2.
2. Stitching in `ScrollShot.Core`: find the vertical overlap between consecutive frames. Start with exact row matching. Add row hashing if needed. Handle sticky headers and repeated content.
3. Frame selection: keep a frame only if it adds about one screen of new content relative to the last kept frame. Limit: 5 screens of stitched content. On reaching it, stop capture and show the green frame (cycle 2 behaviour).
4. Releasing LMB stitches the kept frames vertically, copies the result with `Clipboard.SetImage`, clears the frames, and shows a tray notification on success.
5. Releasing F9 while LMB is held: keep the current behaviour (discard) until the owner decides.
6. Settings window is not in this cycle.

Acceptance:
- Unit tests pass for: overlap detection, frame selection, the 5-screen limit, sticky header, repeated content.
- Owner's live test on the PC: the result pastes into a browser or a document.

Design decision for review: the overlap threshold for frame selection depends on the observed scroll per step. Mark it as requires verification until the live test.

## Cycle 4: settings window
Base: `main` after cycle 3 is merged.
Steps:
1. Settings window: hotkey (F9 default, single key allowed), frame limit fixed at 5 for now.
2. Save to `%APPDATA%\ScrollShot\settings.json`.
3. Replace the "Settings opens settings.json" tray action with the window.

Acceptance: settings save and reload; the new hotkey takes effect after restart.

## Guard notes (proposed, for review on cycle 1)
- Screenshots may contain passwords or personal data. Keep frames in memory only. Do not write them to disk. Clear them after the clipboard copy.
- The app needs no network access. It must not send data anywhere.
- Handle hotkey registration failure without crashing.

## Expected output
Each cycle writes `tasks/outbox_task_ScrollShot.md` (English): what was done, how, status, branch and commit.

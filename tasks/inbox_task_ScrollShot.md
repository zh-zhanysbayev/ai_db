# inbox_task_ScrollShot

Status: updated 2026-12-15; cycle 3 ready for dispatch
Project: ScrollShot
Spec: `tasks/preview_task_ScrollShot.md` (read items 3–11 and the Modes section)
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
Goal: camera mode and motor per spec items 1–3, 9–10. Stitching comes in cycle 3.
Note: cycle 2 captures on every wheel step and limits to 5 frames. Both are superseded by cycle 3 (items 4–5 of the spec). Do not port that behaviour forward.

Steps:
0. Hotkey parser: accept a single key (F9) in addition to modifier combinations. Default in settings: `"Hotkey": "F9"`. Update the parser tests.
1. F9 held shows a dim layer. The layer is excluded from captures.
2. LMB held: draw the rectangle. It can be adjusted in any direction.
3. While LMB is held, each wheel step captures one frame of the rectangle. Keep frames in memory.
4. The 5th frame stops capture and shows a green frame at the monitor edges. The green frame is excluded from captures.
5. Wheel without LMB held does not capture.

Acceptance:
- Exactly 5 frames at the limit (cycle 2 behaviour).
- Overlays do not appear in the captured frames (test).
- F9 held activates camera mode. Releasing F9 ends it.
- Pressing LMB again while F9 is held starts a new capture.

## Cycle 3: stitching, bursts, clipboard
Base: `scrollshot/cycle-2`. Work branch: `scrollshot/cycle-3`. Read the task files from `main` (`git show main:tasks/...`). The cycle 2 branch has older task files.
Goal: capture by scroll bursts, stitch the kept frames into one image, copy it to the clipboard at LMB release or at the limit, and count the limit in scroll bursts.

Steps:
1. Frame 1: capture the current view inside the rectangle before any scroll. Trigger: first wheel event or end of drag, whichever comes first (builder's choice; requires verification in live test).
2. Scroll bursts (LMB held, camera mode on): a burst starts at the first wheel event after idle. It ends after a pause with no wheel events. Pause threshold is a named setting with an injectable value for tests (requires verification in live test). Take one frame at the end of each burst. Each burst counts toward the limit.
3. Frame selection in `ScrollShot.Core`: find the vertical overlap between the new frame and the last kept frame. Keep the frame only if it adds about one screen of new content. Start with exact row matching; add row hashing if needed. Handle sticky headers and repeated content.
4. Order: stitch kept frames by overlap, not by wheel direction. Scroll up and down are both allowed.
5. Limit: 5 scroll bursts after frame 1. When the 5th burst is captured, stitch the kept frames, copy the result with `Clipboard.SetImage` at once (LMB still held), clear the frames, show the green frame at the monitor edges (excluded from captures), and keep wheel scrolling normal. LMB release afterwards only stops the motor; it does not copy again.
6. LMB released before the limit: stitch the kept frames, copy the result with `Clipboard.SetImage`, clear the frames, and show a tray notification on success.
7. F9 released while capture is running: interrupt capture, discard frames, copy nothing, end camera mode. This replaces the old "keep discard until owner decides" note from the previous draft; the owner decided it.
8. Settings window is not in this cycle.

Acceptance:
- Unit tests pass for: frame 1 capture, burst detection with the injectable pause threshold, the 5-burst limit with automatic copy, F9 interruption with no copy, overlap detection, frame selection, sticky header, repeated content.
- Overlay exclusion still passes (cycle 2 test).
- Owner's live test on the PC: the result pastes into a browser or a document.

Design decisions for review (requires verification until the live test):
- Pause threshold value.
- Frame 1 trigger.
- Whether a burst with no new content still counts toward the limit (current reading: yes).

## Cycle 4: settings window
Base: `main` after cycle 3 is merged.
Steps:
1. Settings window: hotkey (F9 default, single key allowed), frame limit fixed at 5 bursts for now, pause threshold as an advanced option.
2. Save to `%APPDATA%\ScrollShot\settings.json`.
3. Replace the "Settings opens settings.json" tray action with the window.

Acceptance: settings save and reload; the new hotkey takes effect after restart.

## Guard notes (proposed, for review on cycle 1)
- Screenshots may contain passwords or personal data. Keep frames in memory only. Do not write them to disk. Clear them after the clipboard copy or after an interrupt.
- The app needs no network access. It must not send data anywhere.
- Handle hotkey registration failure without crashing.

## Expected output
Each cycle writes `tasks/outbox_task_ScrollShot.md` (English): what was done, how, status, branch and commit.

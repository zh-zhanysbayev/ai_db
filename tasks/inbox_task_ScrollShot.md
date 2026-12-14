# inbox_task_ScrollShot

Status: updated 2026-12-15; cycle 5 (fix round) and cycle 6 (adjustable rectangle, sampling) ready for dispatch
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

## Cycle 5: fix round (overlay blocks wheel; black captures after first use)
Base: `scrollshot/cycle-4` (contains cycle 3 and cycle 4). Work branch: `scrollshot/cycle-5` (continue on it, do not recreate). Read the task files from `main` (`git show origin/main:tasks/...`).

Status:
- Steps 1–3 (diagnostics, fresh overlay windows per session, re-applied styles): black captures fixed; wheel still blocked.
- Step 4 (PostMessage to the top-level window under the cursor): screenshots work; scroll still does not work in Firefox (MozillaWindowClass) or in Explorer (CabinetWClass). Forwards log `post ok`, every burst is `NoNewContent`. Target ignored the posted message.
- Owner decision (2026-12-15): option A, keep F9 and fix scrolling while F9 is held. Option B (LMB-only capture) rejected: LMB is needed for normal text selection and drag-scroll. Step 6 is the next step: a split test to find the cause before any new design.

Steps:
5. Forward with `SendMessageTimeout` to the deepest child window under the cursor. Find the top-level non-overlay window under the cursor (as in step 4). Find its child at the cursor point with `ChildWindowFromPointEx` (`CWP_SKIPINVISIBLE`), repeat until no child is found. Send `WM_MOUSEWHEEL` to that child with `SendMessageTimeout` (`SMTO_ABORTIFHUNG`, timeout 50 ms). Do not call `SendMessage` inside the low-level hook: the hook must return quickly (`LowLevelHooksTimeout`). Queue the forward to a worker thread and return from the hook at once. The hook still does not consume the wheel event.
6. Log each forward: top-level class, child class, return value of `SendMessageTimeout`, last error when it returns 0, and whether it timed out.
7. Check for double scroll: if the original wheel event also reaches the page, forwarding doubles the scroll. Log whether the overlay was topmost under the cursor at the time of the event (the forward only happens in that case, so this should not occur; confirm in the live test).

6. Diagnostic split. Add two keys to `settings.json`, both off by default. They change nothing in the normal build:
   - `"DiagnosticNoOverlay": true`: camera mode runs (hook, LMB, frames), but no overlay window is shown. Tests whether the overlay blocks the wheel.
   - `"DiagnosticNoForward": true`: the wheel is not forwarded at all. Tests whether the hook alone blocks the wheel.
   Log at startup which diagnostic keys are on. Do not add them to the settings window (cycle 4).
   Purpose: decide between two causes before changing the design. Owner test with F9 held, no LMB: (a) `DiagnosticNoOverlay`: does the page scroll? (b) `DiagnosticNoForward`: does the page scroll?
   If (a) scrolls, the overlay is the blocker. If (a) does not scroll, the hook or the mode is the blocker.
   Owner's observation to keep in mind: with LMB held the page freezes inside the rectangle (no scroll) as well. Record that in the outbox; do not design around it yet.

7. Replace the full-screen overlay with an outline. Confirmed by step 6: the full-screen overlay window blocks the wheel, and the page scrolls when it is not shown. Owner choice (2026-12-15): outline around the selection only.
   - Remove the full-screen dim layer from the normal path. No full-screen window is created in camera mode.
   - Selection outline: four thin opaque windows (2 px, not layered, `AllowsTransparency=false`) placed along the four edges of the rectangle. Update them while the rectangle is drawn. Mark them `WS_EX_TRANSPARENT`, `WS_EX_NOACTIVATE`, `WS_EX_TOOLWINDOW`, and exclude them from capture with `WDA_EXCLUDEFROMCAPTURE`.
   - Limit signal: the green frame at the monitor edges uses the same approach: four thin edge windows, not covering the centre. Excluded from capture.
   - Log each show of an outline or edge window: rectangle, `WS_EX_TRANSPARENT` state, display affinity.
   - Capture-area diagnostics: for each capture, log the selection in logical and physical pixels (with the scale factor), and the size of the stitched result. This answers the owner's question about a capture covering only a third of the selection.
   - `DiagnosticNoOverlay` is no longer needed for scrolling. Keep the key (default false) for future tests.

Test rules (apply to every step):
- Do not open applications, move the mouse, press keys or use the screen. The owner runs live tests.
- Tests that create real overlay windows on the desktop are off by default. Enable them only with environment variable `SCROLLSHOT_DESKTOP_TESTS=1`. Each such test closes all its windows and stops its hooks in a `finally` block.
- Before reporting, make sure no test host or ScrollShot process is left running (check with `tasklist`), and state the result in the outbox.

Acceptance:
- Build 0 warnings; all tests pass with desktop tests off by default.
- Owner's live test, Firefox maximized and an Explorer folder with many files: with F9 and LMB held, the wheel scrolls the page; bursts show changing frames (not `NoNewContent`) when the content moves.

Design decisions (requires verification in the live test):
- Whether `SendMessageTimeout` to the child window reaches the content (step 5).
- Whether the forwarded wheel and the original event never both scroll (step 7).

## Cycle 6: adjustable rectangle and sampling during scroll
Base: `scrollshot/cycle-5` (contains cycles 3–5 with the selection outline). Work branch: `scrollshot/cycle-6`. Read the task files from `main` (`git show origin/main:tasks/...`). Spec: items 3, 4, 5 and the edit table rows 12–13 in `tasks/preview_task_ScrollShot.md`.
Reason (owner's live test, 2026-12-15 02:24–02:26, log `c2adcb02`): the rectangle locks on a 600 ms pause (`Drag ended (pointer still)`) before any scroll, so it cannot be stretched. One burst's scroll is larger than a small selection (`NoOverlap`), or the page barely moved (`TooLittleNewContent`, `NoNewContent`), so only frame 1 is stitched. Owner agreed to both changes below.

Steps:
1. Adjustable rectangle. While LMB is held, the rectangle can be drawn and adjusted. Remove the lock on `Drag ended (pointer still)`. Frame 1 is taken at the first wheel movement, before the page moves (the grab stays synchronous inside the wheel event, as in cycle 3). If the wheel never moves, frame 1 is taken at LMB release, as before. The outline windows follow every change. After frame 1 the rectangle is fixed.
2. Sampling during wheel movement. From the first wheel movement until the burst pause, take a sample of the rectangle every `SampleIntervalMs` (default 100; allowed 50–300; in `settings.json`, not in the settings window). A burst still starts at the first wheel event after idle and ends after `BurstPauseMs` with no wheel events. Each burst counts once toward the limit of 5, as before.
3. Memory limit. Do not store every sample. Stitch incrementally: keep a sample only if it adds new content (overlap with the last kept sample), and append it to the growing stitched buffer. Discard the raw sample at once. The buffer must not exceed 5 selection heights of content (for a 718×658 selection that is about 9.4 MB). Zero the buffer after copy or interrupt, as before.
4. Counts and tail. The log must count kept samples and the tail separately: for example `stitched 3 kept + tail 1 into 699x590`. The clipboard copy must match the logged size.
5. Logging. Per burst, one line: number of samples taken, number kept, outcome (`Burst N/5: kept K of S`, or `NoOverlap`, `TooLittleNewContent`, `NoNewContent` as before). Do not log every sample.
6. Keep unchanged: frame 1 trigger rules for LMB release, F9 interrupt with no copy, the green limit frame at the monitor edges, the outline windows, the cycle 5 diagnostic keys (default off), and the 600 ms `DragEndPauseMs` setting (now unused for locking; remove it only if no code path uses it).
7. Clipboard quality: do not change the clipboard format in this cycle. The owner will send an example of the quality problem first.

Acceptance:
- Build 0 warnings; tests pass. Add unit tests for: rectangle adjusted after a 1-second pause still changes the capture area until the first wheel movement; sampling every 100 ms with a scroll step larger than the selection height still stitches when the samples overlap; the memory cap; the count and tail in the log.
- Owner's live test in Firefox: draw a small rectangle, pause for 1 second, resize it, then scroll. Expected: the stitched image contains more than frame 1, the burst lines show `kept` greater than 1 for most bursts, and the green limit frame still appears at the end.

Design decisions (requires verification in the live test):
- The sample interval (100 ms) against the speed of Firefox smooth scrolling.
- Whether the memory cap of 5 selection heights is enough for the owner's usual selections.

## Guard notes (proposed, for review on cycle 1)
- Screenshots may contain passwords or personal data. Keep frames in memory only. Do not write them to disk. Clear them after the clipboard copy or after an interrupt.
- The app needs no network access. It must not send data anywhere.
- Handle hotkey registration failure without crashing.

## Expected output
Each cycle writes `tasks/outbox_task_ScrollShot.md` (English): what was done, how, status, branch and commit.

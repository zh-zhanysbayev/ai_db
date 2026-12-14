# outbox_task_ScrollShot

Project: ScrollShot
Cycle: 5 (fix round: overlay blocks wheel; black captures after first use)
Status: **success on build and automated tests; the fix itself requires verification in the owner's live test (Firefox, maximized)**
Branch: `scrollshot/cycle-5` (pushed to origin, not merged into `main`). Base: `scrollshot/cycle-4` at `a0252b3`.
Commit: head of `scrollshot/cycle-5`.
Task files were read from `origin/main` (`aecc3ca`).

## Wheel path taken
**Step 3 only (re-apply styles and exclusion).** Step 4 (the hook forwarding `WM_MOUSEWHEEL`) is **not implemented**: I have not run a live test, so I cannot say whether step 3 alone fixes the wheel. If the live test still shows the page not scrolling with F9 held, step 4 is the next change. The log lines from step 1 will show whether `WS_EX_TRANSPARENT` is still set at that point.

## What was done
1. **Diagnostics (first).**
   - Every time an overlay window becomes visible, the log gets one line: monitor rectangle, real window rectangle, `WS_EX_TRANSPARENT`, `WS_EX_NOACTIVATE`, `WS_EX_TOOLWINDOW` (read with `GetWindowLongPtr`), and the value from `GetWindowDisplayAffinity`. Example: `Overlay shown: monitor 0,0 1920x1080; window 0,0 1920x1080; WS_EX_TRANSPARENT=True ... display affinity=0x11`.
   - Not on every state update: that would write a line per mouse move. Instead the styles and affinity are read back on every update, and a line `Overlay REPAIRED (style or affinity was lost)` is written if anything had been lost.
   - `CaptureController` logs `WARNING: frame 1 is black (mean ...)` or `WARNING: burst N is black (...)` when a grabbed frame has a mean below 2 per channel (`Frame.MeanChannel`, sampled, never writes pixels).
2. **Fresh windows per session.** `OverlayManager` creates the overlay windows when camera mode turns on and closes them when it turns off (`Hide()` now closes). No window is reused across sessions.
3. **Styles and exclusion re-applied.** `OverlayWindow.ApplyProtection` (click-through styles, exact bounds, `WDA_EXCLUDEFROMCAPTURE`) runs at creation and on every show, and again whenever a state update finds a style or the affinity missing. It is idempotent.
4. Cycle 3 logic (frame 1, bursts, limit, copy, F9 interrupt) and the settings window are unchanged.

## Test results
- `dotnet build ScrollShot.sln -c Release`: 0 warnings, 0 errors.
- `dotnet test ScrollShot.sln -c Release`: **105 passed, 0 failed** (100 before, plus 5 new).
- New tests: `OverlaySessionTests` (real windows on the desktop, three sessions in a row: windows are new each time, and the three styles and affinity 0x11 are read back from Windows each time; styles and affinity removed on purpose are repaired on the next show) and `BlackFrameWarningTests` (frame 1 and burst warnings with their index, no warning on normal frames, mean separates black from content).
- The cycle 2 overlay exclusion test still passes.
- Not reproduced here: the black captures and the blocked wheel were seen only in your live run; this machine had no such failure to reproduce, so the cause is still unconfirmed.

## Requires verification (live test)
- Whether step 3 alone restores wheel scrolling in Firefox with F9 held (decides whether step 4 is needed).
- Whether the first and every later capture in one app run show page content, not black. If a capture is still black, the log now shows the overlay state and the black warning for that frame.
- Whether creating windows per session adds a visible delay when camera mode turns on. Not measured.
- Suspected cause (windows reused, styles set once) is unconfirmed; the diagnostic lines will show it.

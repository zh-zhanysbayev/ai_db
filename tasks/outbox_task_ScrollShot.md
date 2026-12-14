# outbox_task_ScrollShot

Project: ScrollShot
Cycle: 5 (fix round: overlay blocks wheel; black captures after first use)
Status: **success on build and automated tests; step 4 requires verification in the owner's second live test (Firefox, maximized)**
Branch: `scrollshot/cycle-5` (pushed to origin, not merged into `main`). Base: `scrollshot/cycle-4` at `a0252b3`.
Commit: head of `scrollshot/cycle-5`.
Task files were read from `origin/main` (`aecc3ca`).

## Wheel path taken
**Step 4 (the hook forwards the wheel).** Step 4 was implemented after a failed live test: with steps 1-3 applied (commit `80175a5`), the owner reported the wheel still blocked in Firefox (maximized) while F9 was held. Step 3 alone was not enough.

## What was done
1. **Diagnostics (first).**
   - Every time an overlay window becomes visible, the log gets one line: monitor rectangle, real window rectangle, `WS_EX_TRANSPARENT`, `WS_EX_NOACTIVATE`, `WS_EX_TOOLWINDOW` (read with `GetWindowLongPtr`), and the value from `GetWindowDisplayAffinity`. Example: `Overlay shown: monitor 0,0 1920x1080; window 0,0 1920x1080; WS_EX_TRANSPARENT=True ... display affinity=0x11`.
   - Not on every state update: that would write a line per mouse move. Instead the styles and affinity are read back on every update, and a line `Overlay REPAIRED (style or affinity was lost)` is written if anything had been lost.
   - `CaptureController` logs `WARNING: frame 1 is black (mean ...)` or `WARNING: burst N is black (...)` when a grabbed frame has a mean below 2 per channel (`Frame.MeanChannel`, sampled, never writes pixels).
2. **Fresh windows per session.** `OverlayManager` creates the overlay windows when camera mode turns on and closes them when it turns off (`Hide()` now closes). No window is reused across sessions.
3. **Styles and exclusion re-applied.** `OverlayWindow.ApplyProtection` (click-through styles, exact bounds, `WDA_EXCLUDEFROMCAPTURE`) runs at creation and on every show, and again whenever a state update finds a style or the affinity missing. It is idempotent.
4. **Step 4: wheel forwarding** (`WheelRouting.cs`, `MouseHook.cs`).
   - On every wheel step the hook still calls the controller and still does not consume the event.
   - It then lists the visible top-level windows in Z-order (`EnumWindows`) and asks `WheelRouting.Choose`: if the topmost window that contains the cursor is an overlay, the target is the first window below it. Hidden, minimized, cloaked and click-through (`WS_EX_TRANSPARENT`) windows never count as the target.
   - The wheel step is posted with `PostMessage(WM_MOUSEWHEEL)` to that top-level window. `wParam` = the wheel delta from the hook in the high word, no key flags (the left button is consumed); `lParam` = screen x, y. The inbox said "same wParam and lParam": the hook's own `wParam` is only the message id, so the equivalent message values are rebuilt from the hook data.
   - When no overlay is on top (for example camera mode off), nothing is forwarded, so there is no double scrolling.
   - Path log lines: `Wheel forwarded past overlay to 0x... (class) (post ok)`, or `Wheel: overlay is under the cursor but no window below it was found; not forwarded`, or the post error.
   - `OverlayManager.IsOverlay` tells the hook which windows are ours.
5. Cycle 3 logic (frame 1, bursts, limit, copy, F9 interrupt) and the settings window are unchanged.

## Test results
- `dotnet build ScrollShot.sln -c Release`: 0 warnings, 0 errors.
- `dotnet test ScrollShot.sln -c Release`: **117 passed, 0 failed** (105 before step 4, plus 12 new in `WheelRoutingTests`).
- `WheelRoutingTests` (pure logic, no display): target is the first real window below an overlay; nothing forwarded without an overlay on top; windows not containing the point are skipped; half-open edges; hidden, minimized, cloaked and click-through windows are never the target; several overlays; overlay with nothing below; empty list; wheel delta (positive and negative) and coordinates (including negative x on a left monitor) packed correctly.
- New tests: `OverlaySessionTests` (real windows on the desktop, three sessions in a row: windows are new each time, and the three styles and affinity 0x11 are read back from Windows each time; styles and affinity removed on purpose are repaired on the next show) and `BlackFrameWarningTests` (frame 1 and burst warnings with their index, no warning on normal frames, mean separates black from content).
- The cycle 2 overlay exclusion test still passes.
- The actual posting to Firefox was not run (no live test on my side; I did not open apps or use the screen).
- Not reproduced here: the black captures and the blocked wheel were seen only in your live run; this machine had no such failure to reproduce, so the cause is still unconfirmed.

## Requires verification (live test)
- Step 4: with F9 held, the page in Firefox (maximized) scrolls, once per notch (no double scroll, no missing steps). Smooth scrolling and burst frames should then show new content. The log shows the forward lines and the target class (Firefox: `MozillaWindowClass`).
- Whether posting to the top-level window is enough for Firefox, or the target must be the child window under the cursor.
- Whether step 3 alone restores wheel scrolling in Firefox with F9 held (decides whether step 4 is needed).
- Whether the first and every later capture in one app run show page content, not black. If a capture is still black, the log now shows the overlay state and the black warning for that frame.
- Whether creating windows per session adds a visible delay when camera mode turns on. Not measured.
- Suspected cause (windows reused, styles set once) is unconfirmed; the diagnostic lines will show it.

# outbox_task_ScrollShot

Project: ScrollShot
Cycle: 5 (fix round: overlay blocks wheel; black captures after first use)
Status: **success on build and automated tests; step 7 requires the owner's live test.** Step 7 (selection outline) added after the step 6 result: the full-screen overlay window was the wheel blocker.
Branch: `scrollshot/cycle-5` (pushed to origin, not merged into `main`). Base: `scrollshot/cycle-4` at `a0252b3`.
Commit: head of `scrollshot/cycle-5`.
Task files were read from `origin/main` (`aecc3ca`).

## Wheel path taken
**Step 5 (SendMessageTimeout to the deepest child, from a worker thread).** History: steps 1-3 fixed the black captures but not the wheel. Step 4 (PostMessage to the top-level window) was implemented after the first failed live test; in the second live test screenshots worked but the target ignored the posted message (Firefox `MozillaWindowClass`, Explorer `CabinetWClass`; log `post ok`, every burst `NoNewContent`). Step 5 replaces the PostMessage in step 4; the step 4 routing (which window is below the overlay) is kept.
If step 5 fails too, the inbox says the next move is a different visual signal for camera mode. That is a spec change and needs the owner's approval; I did not start it.

## Step 7 (this round): selection outline instead of a full-screen overlay
Steps 1-6 stay as they are, except that the full-screen dim is gone from the normal path.
- **No full-screen window and no dim layer.** F9 held (camera mode) now shows nothing by itself. This changes spec item 2 ("F9 held dims the screen"); the owner chose the outline (2026-12-15 per the inbox).
- **Selection outline:** four thin solid bars (2 px) just outside the rectangle (top, bottom, left, right), so they never cover the captured area. They follow the pointer while the rectangle is drawn. Geometry is in `ScrollShot.Core/Capture/OutlineGeometry.cs`.
- **Limit frame:** four 6 px edge bars per monitor (top, bottom, left, right), not covering the centre.
- **Each bar** is an `OverlayWindow`: opaque, not layered (`AllowsTransparency=false`), `WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`, `WDA_EXCLUDEFROMCAPTURE`. Styles and exclusion are applied at creation, on every show, and repaired if lost (steps 1-3 logic kept). Bars are created when needed, closed when not needed, and all closed when camera mode ends.
- **Log on each show of a bar:** `Overlay <kind> <side> bar shown: rectangle ...; window ...; WS_EX_TRANSPARENT=... display affinity=0x11` (repairs are logged as `REPAIRED`). Moving a visible bar is not logged (it would write a line per mouse move).
- **Capture-area diagnostics, for every capture:**
  - `Capture area: selection physical X,Y WxH; logical WxH; scale factor S; frame 1 grabbed WxH physical`
  - `Copied to clipboard: N frames stitched into WxH physical (WxH logical, scale S); selection was WxH physical`
  - `Grab clipped to the virtual screen: wanted ..., got ..., (virtual screen ...)` if the grab had to be cut.
  - The scale is the monitor DPI / 96 (`GetDpiForMonitor`). Numbers in the log use the invariant culture.
- The wheel forwarding (steps 4-5) is still in the hook but should now rarely trigger: it only acts when a bar is the window under the cursor. `DiagnosticNoOverlay` is kept (default false).
- Observation to keep: with LMB held the page froze inside the rectangle too. With the outline there is no window over the rectangle, so this should be gone; the live test decides.

## Owner test (step 7)
Restart ScrollShot (it must be the new build), make sure both diagnostic keys are false. Open Firefox with a long page. Hold F9, press and hold LMB and draw a rectangle over the page, then scroll the wheel **once**, then release (and take the screenshot by pasting it into a document).
Look for:
1. **Screen:** no dim, only a thin blue frame around the rectangle (and a thin green frame at the monitor edges after the 5th burst). The page scrolls under it, with F9 held and also with LMB held.
2. **Log, `Overlay selection ... bar shown` lines:** `WS_EX_TRANSPARENT=True`, `display affinity=0x11` for all four bars.
3. **Log, `Capture area:`:** physical size vs logical size and the scale factor. If the pasted picture covers only a third of the selection, compare: (a) the physical selection, (b) `frame 1 grabbed`, (c) the stitched size, (d) any `Grab clipped` line. A scale factor of 1.00 on a high-DPI screen would mean the process is not seeing the real DPI.
4. **Log, burst lines:** `Burst 1/5: Kept` (not `NoNewContent`) after the page moved. If the wheel was forwarded the log has `Wheel forwarded ...`; with the outline it should appear only when the cursor is exactly on a bar, and each notch must move the page once.
5. **Pasted picture:** the blue frame must not be in it.
Send the log of that run.

## Step 6 (previous round): diagnostic split
Only step 6 was implemented. Normal behaviour is unchanged (both keys are off by default).
- `settings.json` has two new keys, both `false` by default (`AppSettings.DiagnosticNoOverlay`, `DiagnosticNoForward`). They are not in the settings window. Saving from the settings window keeps their current values (it would otherwise have wiped them).
- `"DiagnosticNoOverlay": true`: camera mode runs (hook, LMB, frames) but `OverlayManager` creates and shows no window.
- `"DiagnosticNoForward": true`: the hook does not forward the wheel (no queue, no worker call). The wheel event is still not consumed.
- Startup log: `Diagnostic keys: none (normal run)` or `Diagnostic keys ON: <names> (this is NOT a normal run)`.
- Changes need an app restart (settings are read at startup).
- Owner's observation recorded, not designed around: with LMB held the page also freezes inside the rectangle (no scroll).

## Owner test
Set one key at a time in `%APPDATA%\ScrollShot\settings.json`, restart ScrollShot, check the first log line says which key is on. Hold F9, **no LMB**, scroll the wheel over Firefox (and an Explorer folder).
1. `"DiagnosticNoOverlay": true` (no overlay window at all): does the page scroll?
   - **Scrolls:** the overlay window is the blocker (the hook and the mode are fine). Next: change how the overlay is shown (a different visual signal) or make it truly invisible to wheel routing.
   - **Does not scroll:** the overlay is not the (only) blocker; the hook or the mode itself blocks the wheel. Next: look at the hook (for example the hook slows the wheel delivery, or the mode changes focus).
2. `"DiagnosticNoForward": true` (overlay shown, wheel not forwarded): does the page scroll?
   - **Scrolls:** the hook alone does not block, and my forwarding was not needed or it was making things worse (check for double scroll in the log). The overlay then does not block this wheel route.
   - **Does not scroll:** consistent with the overlay or the mode blocking; compare with test 1. Both tests failing points at the hook or the mode, not the overlay.
Turn the key back to `false` (or remove it) after each test.

## What was done (steps 1-5)
1. **Diagnostics (first).**
   - Every time an overlay window becomes visible, the log gets one line: monitor rectangle, real window rectangle, `WS_EX_TRANSPARENT`, `WS_EX_NOACTIVATE`, `WS_EX_TOOLWINDOW` (read with `GetWindowLongPtr`), and the value from `GetWindowDisplayAffinity`. Example: `Overlay shown: monitor 0,0 1920x1080; window 0,0 1920x1080; WS_EX_TRANSPARENT=True ... display affinity=0x11`.
   - Not on every state update: that would write a line per mouse move. Instead the styles and affinity are read back on every update, and a line `Overlay REPAIRED (style or affinity was lost)` is written if anything had been lost.
   - `CaptureController` logs `WARNING: frame 1 is black (mean ...)` or `WARNING: burst N is black (...)` when a grabbed frame has a mean below 2 per channel (`Frame.MeanChannel`, sampled, never writes pixels).
2. **Fresh windows per session.** `OverlayManager` creates the overlay windows when camera mode turns on and closes them when it turns off (`Hide()` now closes). No window is reused across sessions.
3. **Styles and exclusion re-applied.** `OverlayWindow.ApplyProtection` (click-through styles, exact bounds, `WDA_EXCLUDEFROMCAPTURE`) runs at creation and on every show, and again whenever a state update finds a style or the affinity missing. It is idempotent.
4. **Step 4: wheel forwarding (routing kept; the PostMessage was replaced by step 5)** (`WheelRouting.cs`, `MouseHook.cs`).
   - On every wheel step the hook still calls the controller and still does not consume the event.
   - It then lists the visible top-level windows in Z-order (`EnumWindows`) and asks `WheelRouting.Choose`: if the topmost window that contains the cursor is an overlay, the target is the first window below it. Hidden, minimized, cloaked and click-through (`WS_EX_TRANSPARENT`) windows never count as the target.
   - The wheel step is posted with `PostMessage(WM_MOUSEWHEEL)` to that top-level window. `wParam` = the wheel delta from the hook in the high word, no key flags (the left button is consumed); `lParam` = screen x, y. The inbox said "same wParam and lParam": the hook's own `wParam` is only the message id, so the equivalent message values are rebuilt from the hook data.
   - When no overlay is on top (for example camera mode off), nothing is forwarded, so there is no double scrolling.
   - Path log lines: `Wheel forwarded past overlay to 0x... (class) (post ok)`, or `Wheel: overlay is under the cursor but no window below it was found; not forwarded`, or the post error.
   - `OverlayManager.IsOverlay` tells the hook which windows are ours.
5. **Step 5: SendMessageTimeout to the deepest child** (`WheelForwarder.cs`, `WheelRouting.DeepestChild`).
   - The hook decides at event time (as in step 4) whether an overlay is topmost under the cursor and which top-level window is below it. If so it only queues a job and returns at once. It never sends inside the hook.
   - One background worker thread takes the jobs in order. It walks down from the top-level window with `ScreenToClient` + `ChildWindowFromPointEx(CWP_SKIPINVISIBLE)` until no child is found (loop and depth guarded), then calls `SendMessageTimeout(WM_MOUSEWHEEL, SMTO_ABORTIFHUNG, 50 ms)` on that child. The wheel delta and screen position are rebuilt from the hook data as in step 4. The original wheel event is still not consumed.
   - Log line for each forward (steps 6 and 7 of the inbox): top-level class and handle, child class and handle, the return value of `SendMessageTimeout` and the message result, last error when it returned 0, whether it timed out (error 1460), and the words "overlay was topmost under cursor" (the forward only happens in that case). A full queue (256) drops the step and logs it.
   - `AppLog` now takes a lock because the worker writes too.
6. Cycle 3 logic (frame 1, bursts, limit, copy, F9 interrupt) and the settings window are unchanged.

## Test results
- `dotnet build ScrollShot.sln -c Release`: 0 warnings, 0 errors.
- `dotnet test ScrollShot.sln -c Release` (desktop tests off by default): **118 passed, 0 failed, 4 skipped** (the 4 skipped are the desktop overlay tests).
- Desktop tests (`OverlayExclusionTests`, `OverlaySessionTests`) now use `[DesktopFact]` and run only with `SCROLLSHOT_DESKTOP_TESTS=1`. I did not run them this round, so no window was created. The exclusion test now closes its backdrop and overlay windows in a `finally` block; the session tests already dispose their manager through `using`.
- New tests (pure logic, no display): `DeepestChildTests` (walks to the deepest child, no child, child equals parent, cycle, the screen point reaches every level); `WheelRoutingTests` from step 4 still pass.
- Not tested automatically: the real `SendMessageTimeout` into Firefox or Explorer. I did not open applications, move the mouse, press keys, use the screen or start ScrollShot.

## Process check (step 7 round)
Build: 0 warnings, 0 errors. Tests: **128 passed, 0 failed, 4 skipped** (desktop tests off; new: `OutlineGeometryTests` (4) and capture-area diagnostics tests (2); the desktop overlay tests were adapted to the bars but not run, so their updated expectations are unverified). `tasklist` / process list: **no `testhost` and no `ScrollShot` process is running.** I did not open applications, move the mouse, press keys or use the screen, and did not start ScrollShot.

## Process check (step 6 round)
Build: 0 warnings, 0 errors. Tests: **122 passed, 0 failed, 4 skipped** (desktop tests off; 4 new tests for the diagnostic keys and the suppressed overlay manager, which needs no display). No `testhost` is running. **A `ScrollShot.App.exe` (PID 2416) is running; I did not start it and did not stop it** (it is presumably your own instance, and it runs the old build until restarted).

## Process check (previous round)
`tasklist` / process list: **no `testhost` and no `ScrollShot` process is running.** Three `dotnet.exe` processes remain: two MSBuild node processes and the Roslyn compiler server (`VBCSCompiler`), left by my builds; they are idle build servers and exit on their own. I left them because killing them is not needed for the check.

## Requires verification (live test)
- **Owner's live test (Firefox maximized, and an Explorer folder with many files):** with F9 and LMB held, the wheel scrolls the page and bursts show changing frames, not `NoNewContent`.
- Whether `SendMessageTimeout` to the child reaches the content (step 5). Read the log: child class (Firefox may have no child, then the top-level is the target), return value, last error, timed out.
- Whether the forwarded wheel and the original event never both scroll (step 7): each notch should move the page once. The log says the overlay was topmost at the time of each forward.
- Request to the owner: I cannot judge scrolling without the screen, so please run the live test and send the log.
- Whether step 3 alone restores wheel scrolling in Firefox with F9 held (decides whether step 4 is needed).
- Whether the first and every later capture in one app run show page content, not black. If a capture is still black, the log now shows the overlay state and the black warning for that frame.
- Whether creating windows per session adds a visible delay when camera mode turns on. Not measured.
- Suspected cause (windows reused, styles set once) is unconfirmed; the diagnostic lines will show it.

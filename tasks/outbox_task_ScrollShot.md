# outbox_task_ScrollShot

Project: ScrollShot
Cycle: 2 (area selection, frames, overlays)
Status: **success on build and automated tests; live input flow requires verification** (see "Requires verification")
Branch: `scrollshot/cycle-2` (pushed to origin, not merged into `main`)
Base: `main` at `6c76b80`
Commit (code): `82ddf07`. The commit that adds this report follows it on the same branch.

Cycle 3 was not started. Waiting for the owner.

## What was done

Step 0 - hotkey parser
- `HotkeyCombo` accepts a single key in addition to modifier combinations. A bare key is accepted only for function keys F1-F24. A bare letter or digit is still rejected, because a global hotkey on a plain letter would break typing.
- Default setting is `"Hotkey": "F9"` (`AppSettings.DefaultHotkey`). The default only seeds a missing settings file.
- Parser tests updated: the cycle 1 tests are unchanged and still pass; single-key cases were added.

Step 1 - dim layer
- F9 held shows a dim layer on every monitor. The layer is excluded from captures (mechanism below).

Step 2 - rectangle
- LMB held draws the rectangle from the press point to the pointer, in any direction (up/down/left/right, flips over the anchor). The rectangle is shown as a bright hole in the dim layer with a white outline.

Step 3 - frames
- While LMB is held, each wheel step captures one frame of the rectangle after a settle delay. Frames are kept in memory only.

Step 4 - limit
- Exactly 5 frames. The 5th frame stops capture and shows a green frame at the monitor edges. The green frame is excluded from captures. The wheel is never consumed, so the page keeps scrolling.

Step 5 - wheel without LMB
- Captures nothing. The wheel is not consumed in any state.

Also: F9 released ends the mode. LMB pressed again while F9 is held starts a new capture (a fresh limit of 5).

## How

Core (`ScrollShot.Core/Capture`, no Windows dependency, fully unit-tested)
- `CaptureController`: state machine `Idle -> Armed (F9 held) -> Selecting (LMB held) -> Draining -> Armed`. Inputs: `HotkeyDown/Up`, `LeftDown/Up`, `Move`, `Wheel`. Outputs go through `ICaptureHost`: `ShowOverlay`, `Grab`, `RunAfterSettle`.
- `ScreenRect` (normalizes corners, intersection), `Frame` (BGRA in memory, `Clear()` zeroes the buffer), `CaptureResult` (frames handed out when LMB is released).
- `AppSettings.FrameSettleDelayMs` (default 200): pause between a wheel step and the grab, so smooth scrolling can finish.

App (`ScrollShot.App`)
- Hold detection: `RegisterHotKey` reports the press (as in cycle 1); a 15 ms timer polls `GetAsyncKeyState` for the release. No keyboard hook is used.
- `MouseHook`: `WH_MOUSE_LL`, installed only while the mode is on. It forwards moves, LMB and wheel to the controller. LMB down/up are consumed while the mode is on, so the page underneath gets no click or drag. Moves and wheel are never consumed.
- `OverlayWindow` / `OverlayManager`: one click-through, never-activated window per monitor. Dim layer with a hole, outline, green limit frame.
- `ScreenGrabber`: GDI `BitBlt` (`SRCCOPY | CAPTUREBLT`) into a DIB section. Memory only.
- `app.manifest`: PerMonitorV2, so hook coordinates, overlay placement and grabbing all use physical pixels.

Overlay exclusion mechanism (closes the cycle 2 "requires verification" item for the build machine)
- `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)`. Needs Windows 10 version 2004 (build 19041) or newer. On older builds the app refuses to enter capture mode and shows a tray notification.
- Finding: a WPF window with `AllowsTransparency=true` is layered, and `SetWindowDisplayAffinity` fails on it with error 8. Verified on build 19045. The overlay therefore uses `AllowsTransparency=false` plus `DwmExtendFrameIntoClientArea(-1)` with a transparent compositor background, which gives per-pixel alpha without a layered window.
- If exclusion fails at runtime, capture mode switches itself off and shows a tray notification. It never captures with a visible overlay.

## Build and test result
- `dotnet build` (projects/ScrollShot, Debug): succeeded, 0 warnings, 0 errors, SDK 8.0.428, Windows 10 build 19045 x64.
- `dotnet test`: **65 passed, 0 failed, 0 skipped.** That is the 8 cycle 1 tests plus 57 new ones:
  - parser: single key, variants, rejects, round trip, default F9, seeding of a missing settings file;
  - controller (fake host): mode on/off, rectangle in all four directions and adjustment, lock after the first wheel step, wheel without LMB, exactly 5 frames (also with fast scrolling before the settle delay), green frame on the 5th frame only, extra steps ignored, restart with LMB, draining on early release, cancel on F9 release, stale grabs ignored, failed grab frees the slot, frames cleared, log carries no pixel data;
  - overlay exclusion on the real screen (below).
- Overlay exclusion test (acceptance "overlays do not appear in the captured frames"). It shows the real dim layer, outline and green frame over an opaque white backdrop and grabs the primary monitor with the app's own `ScreenGrabber`:

  | Run | Screen changed | Edge ring changed | Windows confirmed excluded |
  |-----|----------------|-------------------|----------------------------|
  | Exclusion on (the app's setting) | 0 % | 0 % | yes |
  | Control, exclusion off | 75 % (everything outside the selection hole) | 100 % on all 4 edges | no |

  The control proves the test can see an overlay. The test needs an unlocked interactive desktop and flashes white and dim windows for about 3 s. The test project now targets `net8.0-windows` and references the App project.
- Real-process smoke run (built `ScrollShot.App.exe`, injected key events only, no mouse input): the process started, stayed alive, had no main window (`MainWindowHandle` = 0). The injected hold of the registered combo logged `Capture mode on` then `Capture mode off`, twice in a row, with no exclusion or grab errors.

## Bugs found and fixed during the cycle
- `Graphics.CopyFromScreen` throws `InvalidEnumArgumentException` for `SourceCopy | CaptureBlt` on current .NET. Every grab would have failed. Replaced with direct GDI `BitBlt`. Found by the overlay test.
- The first overlay design (`AllowsTransparency=true`) could not be excluded (error 8, see above). Found by the overlay test; replaced with the DWM approach.
- A first version of the overlay test used the live desktop and gave misleading numbers on a dark theme. It now uses a white backdrop window.

## Decisions to review (mid architect / guard)
1. **First view is never in the frames.** Each frame is grabbed after a wheel step, so the view before the first step is not captured, and frame 1 is the view after step 1. Spec item 4 and the inbox both say "each wheel step captures one frame", so this is implemented as written. Question: should the initial view also be captured (for stitching)? That would change what "exactly 5 frames" means.
2. **One wheel step is usually about 3 lines (~100 px), not a screen.** Spec says "one frame = one screen of scrolling". With the limit of 5 frames, one capture then covers about 5 wheel steps. Question for the owner: is that the intended reach?
3. **The rectangle is locked after the first wheel step.** Every frame has the same size, which stitching needs. Before the first step the rectangle follows the pointer in any direction.
4. **F9 released while LMB is held** cancels the capture and discards its frames. Cycle 4 says only "releasing the combo ends capture mode". Question: finish and copy instead of discard?
5. **LMB released with 0 frames** produces nothing (no single-screen capture). Spec item 6 does not say what a capture without any wheel step should produce.
6. **Wheel direction is not filtered.** Scrolling up also counts as a step. Frames would then arrive in reverse order for stitching in cycle 3.
7. Rectangles smaller than 8 px on either side are treated as an accidental click: wheel steps then capture nothing.
8. While the mode is on, LMB is consumed so the page gets no click or drag. If F9 is released while LMB is down, the hook stays until LMB is released, so the click pair stays matched.

## Guard notes
- No network code. No data leaves the process.
- Frames exist only in memory and are never written to disk. `Frame.Clear()` zeroes the buffer. Until cycle 3/4 consume them, the result handler clears the frames right after logging. Frames are also cleared on cancel.
- The log (`%APPDATA%\ScrollShot\scrollshot.log`) records events only (mode on/off, frame counts and sizes). No pixels and no keystrokes.
- No keyboard hook. The mouse hook is installed only while the mode is on, and the key state read is only the configured hotkey key.
- No secrets were read or printed. `.env` was not opened.

## Requires verification (требуется проверка)
- The full live flow with real mouse input: draw the rectangle with LMB, scroll with the wheel, 5 frames, green frame, LMB release, a new capture with LMB while F9 is held. Only the controller logic (with a fake host) and the key-hold part of the real process were verified.
- Registration of a bare `F9` in the real process. The owner's `%APPDATA%\ScrollShot\settings.json` has `"Hotkey": "Alt+F9"` (left from cycle 1 testing), so the smoke run used `Alt+F9`. The file was not modified. To test the new default, set `"Hotkey": "F9"` or delete the file.
- Other apps' reaction to a lone F9 key-up: the press is consumed by `RegisterHotKey`, but the release still reaches the foreground app.
- `FrameSettleDelayMs` = 200 on real apps (browsers animate scrolling for roughly 100-300 ms).
- Multi-monitor and mixed-DPI setups. Overlays are one window per monitor and re-apply their bounds on a DPI change, but the exclusion test ran on the primary monitor only.
- Windows 10 builds older than 19041 (the refusal path and its tray notification).
- Overlay exclusion with other capture tools (the test uses GDI `BitBlt`). `WDA_EXCLUDEFROMCAPTURE` is documented for all capture APIs, but only GDI was checked.

## Other notes
- My test and smoke runs appended lines to the owner's real `%APPDATA%\ScrollShot\scrollshot.log`, including error lines from the early failed runs. The .NET `ApplicationData` folder ignores the `APPDATA` environment variable, so the redirect I tried had no effect. Nothing else in that folder was changed.
- The tray "Settings" item still opens `settings.json` in the default editor. The Settings window is planned for cycle 4.
- `WFAC010` is suppressed in the App project: it is a WinForms analyzer, and a WPF app must declare per-monitor DPI in the manifest.
- Untracked `prompts/` in the repo was left alone and not committed.
- Cloud builds of WPF were not tried; this cycle was built and tested locally on Windows.

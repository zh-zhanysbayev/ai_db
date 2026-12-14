# outbox_task_ScrollShot

Project: ScrollShot
Cycle: 3 (stitching, bursts, clipboard)
Status: **success on build and automated tests; live input flow, clipboard paste and the three design values require verification in the owner's live test**
Branch: `scrollshot/cycle-3` (pushed to origin, not merged into `main`). Base: `scrollshot/cycle-2` at `19536ac`.
Commit (code): see the git log of the branch; the commit that adds this report is the branch head.

Task files were read from `origin/main`, not from the branch.

## What was done

1. **Frame 1.** The first view inside the rectangle is taken before any scroll. Trigger: first wheel event, drag end, or LMB release, whichever comes first. The grab is synchronous inside the wheel event, so it happens before the page moves (the wheel is never consumed). "Drag end" = the pointer stands still for `DragEndPauseMs` after drawing. The rectangle is locked from frame 1 on.
2. **Scroll bursts.** A burst starts at the first wheel event after idle and ends after `BurstPauseMs` with no wheel events. One frame is taken at the end of each burst. Every burst counts toward the limit. Both pauses are named settings (`settings.json`) and constructor options (`CaptureOptions`), injected in tests through a fake timer.
3. **Frame selection** (`ScrollShot.Core/Stitching/FrameStitcher.cs`). Exact row matching on row hashes against the last kept frame. A frame is kept if it adds at least half a screen of rows not yet covered ("about one screen", lenient). A frame that adds less is held as a *tail* and is used at the end only if nothing better arrives, so a short last scroll is not lost. Sticky headers and footers are measured as rows identical at the same screen position in both frames, excluded from matching, and drawn once in the result. Lazy loading is tolerated: at least 90% of the informative (non-uniform) overlap rows must match. Repeated content: fully periodic content takes the smallest shift; a block that repeats once does not cause a false match.
4. **Order.** Frames are placed by overlap offset, not wheel direction. Up and down both work; a frame that shows only already covered content is dropped.
5. **Limit.** The 5th burst stitches, copies with `Clipboard.SetImage` at once (LMB still held), clears the frames, and shows the green frame (excluded from captures). The motor idles (new `Limited` phase). Wheel stays normal. LMB release afterwards only returns to camera mode: no second copy, no notification.
6. **LMB release before the limit.** Stitch, copy, clear, tray notification on success (and on failure). If a burst is still running, the capture ends at its pause (`Draining`).
7. **F9 released during a capture.** Frames are cleared and zeroed, nothing is copied, camera mode ends. Timers that were already queued are ignored (session counter).
8. No settings window (cycle 4).

Other changes: `ICaptureHost` now has `StartTimer`, `CopyToClipboard`, `Notify` (replaces `RunAfterSettle`). `FrameSettleDelayMs` is removed from settings, `BurstPauseMs` and `DragEndPauseMs` are added (an old file with the removed key still loads). `CaptureHost` converts the stitched BGRA frame to a frozen `BitmapSource` (Bgr32) and calls `Clipboard.SetImage` with 5 retries for a busy clipboard.

Guard notes: frames are kept in memory only, never written to disk. Every frame is zeroed after the copy, on interrupt, on a new capture and when the stitcher drops it. The clipboard holds the final image by design. No network use.

## Test results

- `dotnet build ScrollShot.sln -c Release`: 0 warnings, 0 errors.
- `dotnet test ScrollShot.sln -c Release`: **84 passed, 0 failed, 0 skipped.**
- New or rewritten: `StitcherTests` (overlap down/up, mixed direction, no new content, frame selection and tail, no overlap, size mismatch, sticky header, sticky footer, both, lazy loading, repeated content, periodic content, blank page, clear). `CaptureControllerTests` rewritten for cycle 3 (frame 1 at wheel / drag end / release, burst detection with injected pause, bursts with no new content, 5-burst limit with automatic copy and green frame, no second copy on release, release before limit, release during a burst, F9 interruption with no copy and frames cleared, stale timers, new capture after limit). Hotkey parser tests and the overlay exclusion test (cycle 2) pass unchanged.
- A ScrollShot.App process from the owner's session was running and locking the Debug output, so the first Debug build was done into a separate output folder (it compiled and passed there too); the final run is Release. I did not stop that process.
- Not tested automatically: real mouse hook, real screen grab, real clipboard paste (needs the owner's PC).

## Requires verification (live test) — values I chose

1. **Pause threshold that ends a burst:** `BurstPauseMs = 350` ms (browsers animate wheel scrolling about 100-300 ms; 350 outlasts it). `requires verification`: too short gives half-scrolled frames, too long feels slow.
2. **Frame 1 trigger:** first wheel event, drag end, or LMB release, whichever comes first. Drag end = pointer still for `DragEndPauseMs = 600` ms. `requires verification`: a pause while still drawing locks the rectangle early; raise the value if this happens.
3. **Burst with no new content:** still counts toward the 5-burst limit (current reading: yes). `requires verification`.

Also unverified: the 0.5-screen keep threshold, the 90% match share, and the behaviour when one burst scrolls more than a screen (no overlap: the frame is dropped and content between is missing).

## Next
Owner's live test: paste the result into a browser or a document, then merge `scrollshot/cycle-3` into `main`. Cycle 4 (settings window) follows.

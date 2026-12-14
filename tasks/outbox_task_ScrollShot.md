# outbox_task_ScrollShot

Project: ScrollShot
Cycle: 6 (adjustable rectangle and sampling during scroll)
Status: **success on build and automated tests; the live behaviour requires the owner's test (Firefox)**
Branch: `scrollshot/cycle-6` (pushed to origin, not merged into `main`). Base: `origin/scrollshot/cycle-5` at `e3cc4f3`.
Commit: head of `scrollshot/cycle-6`.
Task files were read from `origin/main`.

## What was done
1. **Adjustable rectangle.** The 600 ms "drag ended" lock is removed. While LMB is held the rectangle follows the pointer in any direction, however long it rests. Frame 1 is taken at the first wheel movement (synchronously inside the wheel event, before the page moves) or at LMB release if the wheel never moves. From frame 1 on the rectangle is fixed. The outline windows follow every change (cycle 5 code unchanged).
2. **Sampling during wheel movement.** From the first wheel movement until the burst pause, the rectangle is sampled every `SampleIntervalMs`. A burst still starts at the first wheel event after idle and ends after `BurstPauseMs` without wheel events; the last sample is taken at that pause. Each burst counts once toward the limit of 5.
3. **Incremental stitching with a memory cap** (`FrameStitcher`, rewritten). A sample is matched to the last kept sample by row overlap; if it adds enough new rows (half a screen of the body) its rows are copied into one growing buffer and the raw sample is cleared at once. Memory holds only: the last kept sample (for matching), one tail candidate, and the buffer. The buffer is allocated once at its cap: **5 selection heights** (header + body + footer rows count). For 718x658 that is 718*658*4*5 = 9.45 MB. A sample that would exceed the cap is refused (`MemoryCap`); the capture then ends exactly like the burst limit: copy at once, green frame, motor idles until LMB release, no second copy. Everything is zeroed after the copy or on F9 interrupt.
   - Sticky header and footer are measured at the first scroll (rows identical at the same screen position) and stored apart; the buffer holds body rows only; the header is drawn once at the top and the footer of the lowest sample at the bottom. Up/down order, lazy-loading tolerance and repeated-content rules from cycle 3 are unchanged.
4. **Counts and tail in the log.** `Copied to clipboard: stitched 3 kept + tail 1 into 718x590 physical (...)`. Kept includes frame 1. The size in the log is the size of the image handed to the clipboard (tested to match).
5. **Per-burst log line:** `Burst N/5: kept K of S` when something was kept; otherwise `Burst N/5: NoOverlap (kept 0 of S)` (or `TooLittleNewContent`, `NoNewContent`; if both kinds occurred the more telling one is shown). Samples are not logged one by one.
6. **Unchanged:** frame 1 at LMB release, F9 interrupt with no copy, green limit frame, outline windows, cycle 5 diagnostic keys (default off), and the clipboard format (step 7: no change). `DragEndPauseMs` stays in `settings.json` and in the settings window, because the settings window still uses it; it is no longer used for locking (the window hint says so). `SampleIntervalMs` is in `settings.json` only (not in the window); the window keeps its value when saving.

## Values I chose (`requires verification`)
- **Sample interval:** `SampleIntervalMs = 100` (allowed 50-300, validated).
- **Memory cap:** 5 selection heights (as the inbox says). Hitting it ends the capture like the limit; this is my reading of "must not exceed" (the alternative is to drop samples and carry on). `requires verification`.
- **Burst pause:** unchanged at `BurstPauseMs = 350`.
- **Keep threshold:** a sample must add at least half of the body height (unchanged from cycle 3). With 100 ms sampling a slow scroll gives many small samples; the tail logic and the next sample (compared with the last kept one) collect them, so nothing is lost, but the keep rule is untested on real scrolling.

## Test results
- `dotnet build ScrollShot.sln -c Release`: 0 warnings, 0 errors.
- `dotnet test ScrollShot.sln -c Release` (desktop tests off by default): **141 passed, 0 failed, 4 skipped** (the 4 desktop overlay tests).
- New or changed tests:
  - Rectangle still changes the capture area after a long pause, until the first wheel movement, then is fixed.
  - Fast scroll of 250 rows with a 100-row selection: stitches fully when sampled at 60-row steps (pixel-checked); the same scroll with one sample at the pause gives `NoOverlap` and only frame 1.
  - Burst log line (`kept 3 of 4`), one line per burst, sample timer reschedules and stops at the pause.
  - Memory cap at controller level (capture ends, green frame, copy of 460 rows, no second copy) and at stitcher level (header/footer counted, buffer bytes within 5 heights, raw samples cleared at once, buffer zeroed).
  - Kept and tail counts in the log match the clipboard size.
  - `SampleIntervalMs` default, range and file read.
- Not tested automatically: real scrolling and sampling speed in Firefox, real clipboard paste.

## Process check
`tasklist` / process list: **no `testhost` and no `ScrollShot.App.exe` is running.** I did not open applications, move the mouse, press keys or use the screen, and did not start ScrollShot.

## Owner test (cycle 6 acceptance)
Restart ScrollShot (new build; diagnostic keys false). In Firefox with a long page: hold F9, hold LMB and draw a **small** rectangle, **pause for 1 second**, then **resize it** (drag the pointer to make it larger), then scroll the wheel (several bursts, a few seconds), release LMB, paste into a document.
Look for:
1. The outline follows the pointer after the pause; the rectangle does not lock before the wheel moves.
2. Log, `Capture area:` line appears only at the first wheel movement and shows the **resized** rectangle.
3. Log, one `Burst N/5:` line per burst with `kept K of S`, **K greater than 1 for most bursts**. S should be about burst length / 100 ms. If K is 0 with `NoOverlap`, the page moved more than the rectangle height between two samples: lower `SampleIntervalMs` (50) or use a taller rectangle.
4. Log, `Copied to clipboard: stitched K kept + tail T into WxH`: the pasted picture has the same size and is more than frame 1 (taller than the rectangle).
5. After 5 bursts: the green frame at the monitor edges and the copy at once; LMB release does not copy again. Also check for a `Memory cap reached` line (then the capture ended earlier than 5 bursts).
6. No blue outline or green frame in the pasted picture. If the picture quality is poor, send an example (step 7: not changed in this cycle).

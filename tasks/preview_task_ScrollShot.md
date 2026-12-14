# preview_task_ScrollShot

Status: updated (owner answers 2026-12-15); cycle 3 pending dispatch
Mode: mid (builder orchestrates; builder and guard review every report)
Stack: C# / .NET 8 + WPF
Platform: Windows 10 x64
Sensitive data: none expected (guard joins if passwords or personal data appear on screenshots)

## Goal
Lightweight tray utility for vertical scrolling screenshots of a selected area, copied to clipboard.

## Modes (owner's terms)
- Camera mode (capture mode): active while F9 is held. Released F9 = camera mode off.
- Motor: active while LMB is held, and only while camera mode is on. LMB held = motor runs and captures. LMB released = motor stops.

## Functional requirements
1. Tray app, no main window. Hotkey F9 (single key, held) activates camera mode. The key is configurable in settings.json. The hotkey must not use Ctrl, Shift or Alt, because they change wheel behaviour (zoom, horizontal scroll, browser back and forward).
2. F9 held dims the screen as a visual indicator. The dim layer is excluded from the screenshot.
3. LMB held (with camera mode on): the user draws a rectangle. The rectangle is the capture area. It can be adjusted in any direction until frame 1 is taken (see item 4).
4. Frame 1 is the current view inside the rectangle. It is taken at the first wheel movement, before the page moves, or at LMB release if the wheel does not move. The rectangle is fixed from that moment. While the wheel moves, frames are sampled at a fixed interval (about 100 ms). A sample is kept only if it adds new content, and kept samples are stitched by overlap, so a fast scroll is captured in full. Each scroll burst (wheel movement start to pause) counts as one toward the limit.
5. Limit: 5 scroll bursts after frame 1. The 5 screens are a boundary, not a fixed height: if the content ends earlier, capture ends earlier. When the 5th burst is captured, capture ends automatically: the stitched result is copied to the clipboard at once (LMB still held), and a green frame appears at the monitor edges. The green frame is excluded from the screenshot. Wheel scrolling continues as normal. LMB release afterwards only stops the motor; it does not copy again.
6. Scroll up and down are both allowed. Stitching decides frame order by overlap, not by wheel direction.
7. LMB released before the limit: stitch the frames captured so far, copy the result to the clipboard, and end the capture.
8. F9 released while a capture is running (LMB held): the capture is interrupted. Frames are discarded and nothing is copied. Camera mode ends.
9. LMB pressed again while F9 is held starts a new capture.
10. Wheel without LMB held is normal scrolling and captures nothing.

## Testing
Builder covers stitching (overlap detection, sticky headers, lazy loading, DPI scaling, repeated content), burst detection with an injectable pause threshold, the 5-burst limit with automatic copy, F9 interruption with no copy, and overlay exclusion from the capture.

## Edits during questionnaire
| # | Initial | Changed to | Source |
|---|---------|------------|--------|
| 1 | Scroll captures frames regardless of LMB | Frames captured only while LMB is held | owner |
| 2 | Combo starts capture | Combo activates camera mode; LMB defines capture | owner |
| 3 | Up to 5 pages | Limit 5 screens; green frame at limit | owner |
| 4 | Overlays not specified | Overlays excluded from screenshot | owner |
| 5 | Hotkey Ctrl+Shift+S (combo) | F9 held, single key. Ctrl, Shift, Alt excluded | owner; Ctrl and Shift break wheel, Alt+F9 jumped back in browser tabs, Fn is not visible to Windows |
| 6 | One wheel step = one frame (about 3 lines, a third of the screen) | Every step captured, frames selected by overlap; limit is 5 screens | owner, option B |
| 7 | Cycles 3 (stitching) and 4 (clipboard) separate | Merged into one cycle; settings window stays in cycle 4 | owner |
| 8 | Every wheel step captures a frame | Frame 1 is the first view; each scroll burst (motion start to pause) captures one frame | owner |
| 9 | Limit counts all frames | Limit is 5 scroll bursts after frame 1 | owner |
| 10 | Stitched result copied only on LMB release | At the limit, stitched result copied at once while LMB is held; LMB release then only stops the motor | owner |
| 11 | F9 release during capture not specified | F9 release with LMB held interrupts capture; nothing copied | owner |
| 12 | Rectangle locks after a 600 ms pause (drag end) | Rectangle stays adjustable until the first wheel movement; frame 1 is taken then | owner, 2026-12-15 |
| 13 | One frame per scroll burst, taken at the pause | Frames sampled during wheel movement (about every 100 ms); kept if they add content; limit still 5 bursts | owner, 2026-12-15 |

## Requires verification
- Mechanism to exclude overlays from capture on Windows 10.
- .NET 8 runtime and deployment size target.
- Sample interval during wheel movement (about 100 ms, value set by builder, tuned in live test).
- Pause threshold that ends a scroll burst (value set by builder, tuned in live test).
- Frame 1 trigger: first wheel event or end of drag, whichever comes first (builder's choice, confirmed in live test).
- Whether a burst with no new content still counts toward the 5-burst limit (current reading: yes).

# preview_task_ScrollShot

Status: dispatched (owner approved)
Mode: mid (builder orchestrates; builder and guard review every report)
Stack: C# / .NET 8 + WPF
Platform: Windows 10 x64
Sensitive data: none expected (guard joins if passwords or personal data appear on screenshots)

## Goal
Lightweight tray utility for vertical scrolling screenshots of a selected area, copied to clipboard.

## Functional requirements
1. Tray app, no main window. Configurable global hotkey (combo) activates capture mode.
2. Combo press dims the screen as a visual indicator. The dim layer is excluded from the screenshot.
3. Left mouse button (LMB) held: the user draws a rectangle. The rectangle is the capture area. It can be adjusted in any direction.
4. While LMB is held, mouse wheel steps capture frames. One frame = one screen of scrolling.
5. Frame limit is 5. On the 5th frame, capture stops and a green frame appears at the monitor edges. The green frame is excluded from the screenshot. Wheel scrolling continues as normal.
6. Releasing LMB stitches the frames vertically and copies the result to the clipboard. Capture ends.
7. Releasing the combo ends capture mode.
8. Pressing LMB again while the combo is held starts a new capture.
9. Wheel without LMB held is normal scrolling and captures nothing.

## Testing
Builder covers stitching (overlap detection, sticky headers, lazy loading, DPI scaling, repeated content) and overlay exclusion from the capture.

## Edits during questionnaire
| # | Initial | Changed to | Source |
|---|---------|------------|--------|
| 1 | Scroll captures frames regardless of LMB | Frames captured only while LMB is held | owner |
| 2 | Combo starts capture | Combo activates mode; LMB defines capture | owner |
| 3 | Up to 5 pages | Exactly 5 frames; green frame at limit | owner |
| 4 | Overlays not specified | Overlays excluded from screenshot | owner |

## Requires verification
- Mechanism to exclude overlays from capture on Windows 10.
- .NET 8 runtime and deployment size target.

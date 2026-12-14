# outbox_task_ScrollShot

Project: ScrollShot
Cycle: 4 (settings window)
Status: **success on build and automated tests; the window itself requires verification in the owner's live test**
Branch: `scrollshot/cycle-4` (pushed to origin, not merged into `main`)
Base: `scrollshot/cycle-3` at `4583044`. The inbox says "`main` after cycle 3 is merged", but cycle 3 is not merged yet (owner's live test pending), so the branch starts from the cycle 3 branch. Merge cycle 3 first, then cycle 4.
Commit: head of `scrollshot/cycle-4`.

## What was done
1. **Settings window** (`SettingsWindow.cs`, built in code): hotkey box (click and press a function key, or type the name; default F9), "Scroll bursts per capture" shown read-only as 5, and an Advanced section with burst pause and drag-end pause in ms. Save and Cancel; inline error text.
2. **Saves** to `%APPDATA%\ScrollShot\settings.json` through the existing `AppSettings.Save`.
3. **Tray "Settings"** now opens the window (one instance; a second click activates it). The "open settings.json" action is removed. After a save a tray notice says to restart.
4. **Validation** in Core (`AppSettings.Validate`): hotkey must parse and must not use Ctrl, Shift or Alt (spec item 1; the parser itself still accepts them, as in cycle 1); burst pause 100-2000 ms; drag-end pause 200-3000 ms. These ranges are my choice (`requires verification`).
5. All settings, including the hotkey, apply after restart, as the acceptance says.

## Test results
- `dotnet build ScrollShot.sln -c Release`: 0 warnings, 0 errors.
- `dotnet test ScrollShot.sln -c Release`: **100 passed, 0 failed** (84 from cycle 3 plus 16 new in `SettingsTests`: defaults, save and reload round trip including the parsed hotkey, missing file, rejected and accepted hotkeys, pause ranges).
- Not tested automatically: the WPF window itself (layout, key capture, tray flow). `requires verification`.

## Next
Owner's live test of cycles 3 and 4, then merge. Hotkey and pause values stay open from cycle 3 (burst pause 350 ms, drag-end 600 ms).

# Algorithm: escalation (mid ↔ senior)

## Going up: mid → senior
1. The sentry grades the project by scale during intake (see `intake.md`).
2. The sentry recommends `senior` when the scale requires it: corporate audience, global distribution, heavy load, corporate reliability and cost requirements. The number of systems is not a marker, because even a simple app touches several systems.
3. The owner decides. The sentry does not switch levels.
4. In senior mode `senior_chief` is the main orchestrator. `mid_builder` and `mid_security` help with architecture and keep reviewing every report from Claude Code.

## Going back: senior → mid
Return to mid mode when either:
- the senior has finished the architecture, and the mids can build it alone; or
- senior-level work is no longer needed. This keeps token use efficient.

Proposal: the senior recommends the return, and the owner decides. Not yet confirmed.

## Record
- The current mode and every switch are written into `preview_task_<project>` and into the log in `logs/`.

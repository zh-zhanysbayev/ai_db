# Algorithm: mid loop (orchestration with Claude Code)

Mode: mid. The main orchestrator is `mid_builder`. Both mids review every report. In senior mode see `escalation.md`.

## Limits
- Per cycle: maximum 6 passes. If the cycle is not closed after 6, the loop stops and goes to the owner, who decides whether to continue or correct course.
- Per project: no limit. A project lives across many versions (v0.1 … v0.N). Changes continue until the run completes.
- Useless attempts: after 2 failed attempts at the same step, the loop aborts with an explanation and a question to the owner.

## Steps
1. Read `preview_task_<project>`. Record what was understood and taken into development, and the mode.
2. Write `inbox_task_<project>`: the plan split into cycles. Each cycle has a goal, steps, and acceptance criteria. Typical cycles: structure, engine, testing, deploy.
3. Claude Code runs the current cycle and writes `outbox_task_<project>`: what was done, how, and the status.
4. `mid_builder` and `mid_security` review the report together. The builder checks stability and functionality. The guard checks security. Disagreements are recorded in the task with reasons. The orchestrator decides.
5. Decide: next cycle, fix within the same cycle (within the limits above), or abort and escalate.
6. Write the algorithm for the next step for Claude Code in `inbox_task_<project>`.
7. Repeat steps 3–6 until the last cycle is done.
8. **Deploy to Cloudflare** only after the owner's explicit confirmation.
9. On completion, the sentry writes `review_task_<project>` in Russian. `preview`, `inbox` and `outbox` files move to `tasks/archive/<project>/`.

## Loop guard (from config)
- Maximum 6 passes per cycle, then the loop goes to the owner.
- Maximum 2 useless attempts at the same step, then abort with `halted_loop`: explanation plus a question to the owner.
- The owner may override either limit.

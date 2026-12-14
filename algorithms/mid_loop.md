# Algorithm: mid loop (orchestration with Claude Code)

Mode: mid. The main orchestrator is `mid_builder`. Both mids review every report. In senior mode see `escalation.md`.

## Iteration limits
- Per cycle: maximum 2 iterations. If the cycle is not done after 2, stop and escalate to the owner.
- No limit per project. A project lives across many versions (v0.1 … v0.N), so a lifetime cap would block later versions.

## Steps
1. Read `preview_task_<project>`. Record what was understood and taken into development, and the mode.
2. Write `inbox_task_<project>`: the plan split into cycles. Each cycle has a goal, steps, and acceptance criteria. Typical cycles: structure, engine, testing, deploy.
3. Claude Code runs the current cycle and writes `outbox_task_<project>`: what was done, how, and the status.
4. `mid_builder` and `mid_security` review the report together. The builder checks stability and functionality. The guard checks security. Disagreements are recorded in the task with reasons. The orchestrator decides.
5. Decide: next cycle, fix within the same cycle (within the limit above), or stop and escalate.
6. Write the algorithm for the next step for Claude Code in `inbox_task_<project>`.
7. Repeat steps 3–6 until the last cycle is done.
8. **Deploy to Cloudflare** only after the owner's explicit confirmation.
9. On completion, the sentry writes `review_task_<project>` in Russian. `preview`, `inbox` and `outbox` files move to `tasks/archive/<project>/`.

## Loop guard (from config)
- Maximum 3 useless attempts in a row.
- On a limit: stop with `halted_loop` and wait for the owner. The owner may override.

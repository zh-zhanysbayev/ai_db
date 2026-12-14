# Algorithm: mid loop (orchestration with Claude Code)

Applies in mid mode (orchestrator: builder). In senior mode the chief replaces the builder as orchestrator.

1. Read `preview_task_<project>` and record which spec was taken.
2. Write `inbox_task_<project>`: the plan split into cycles. Each cycle has a goal, steps, and acceptance criteria. Typical cycles: structure, engine, testing, deploy.
3. Claude Code runs the current cycle and writes `outbox_task_<project>`: what was done, how, and the status.
4. The orchestrator reads the report. The guard reviews it for security (see `agents/02_mid_security`).
5. The orchestrator decides: next cycle, fix in the same cycle, or stop.
6. The orchestrator gives Claude Code the algorithm for the next step, in `inbox_task_<project>`.
7. Steps 3–6 repeat until the last cycle is done.
8. **Deploy to Cloudflare** happens only after the Actor's explicit confirmation.
9. When the project is complete, the sentry writes `review_task_<project>` in Russian. The preview, inbox and outbox files move to `tasks/archive/<project>/`.

## Loop guard (from config)
- Maximum 6 iterations per project.
- Maximum 3 useless attempts in a row.
- On a limit: stop with `halted_loop` and wait for the Actor. The Actor may override.

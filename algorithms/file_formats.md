# File formats

All files are per project: `<type>_task_<project-name>.md`. The project name is the link between the preview, inbox, outbox and review of one project.

## preview_task_<project> (sentry → mid)
- Written by the sentry: the spec and the column of changes made during the questionnaire.
- Recorded by the mid: what it understood and took into development, and the mode.

## inbox_task_<project> (mid → Claude Code)
- Language: English.
- Contents: the plan split into cycles. Each cycle has a goal, steps and acceptance criteria.

## outbox_task_<project> (Claude Code → orchestrator)
- Language: English.
- Contents: for each cycle, what was done, how, and the status. Written by Claude Code, read by the mids.

## review_task_<project> (sentry → owner)
- Language: Russian.
- Contents: the detailed final report of the run by the collegium (mid + Claude Code, or senior + Claude Code).

## Archive
- On completion, the preview, inbox and outbox files move to `tasks/archive/<project>/`.
- Logs in `logs/` keep the audit trail.

# File formats

All files are per project: `<type>_task_<project-name>.md`.

## preview_task_<project> (intake → mid)
- Language: English for the spec, column of edits in Russian (proposal).
- Contents:
  - the spec as handed over;
  - the column of changes made during the questionnaire;
  - the mode (mid or senior) and the reason for it;
  - the spec the mid took from the sentry.

## inbox_task_<project> (mid → Claude Code)
- Language: English.
- Contents: the plan split into cycles. Each cycle has a goal, steps and acceptance criteria.

## outbox_task_<project> (Claude Code → orchestrator)
- Language: English.
- Contents: for each cycle, what was done, how, and the status. Written by Claude Code, read by the orchestrator.

## review_task_<project> (sentry → Actor)
- Language: Russian.
- Contents: the detailed final report of the run by the collegium (mid + Claude Code, or senior + Claude Code).

## Archive
- On completion, the preview, inbox and outbox files move to `tasks/archive/<project>/`.
- The archive keeps the history of the project. Logs in `logs/` keep the audit trail.

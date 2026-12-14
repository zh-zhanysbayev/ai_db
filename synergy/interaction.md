# Synergy: how the agents work together

## Chain
Actor → `01_sentry_checkpoint` → `preview_task` → mid (orchestrator) ↔ Claude Code via `inbox_task` / `outbox_task` → `review_task` → `01_sentry_checkpoint` → Actor.

## Roles
- **Sentry (01):** the only agent that talks to the Actor. Intake, questionnaire, simple answers, final review.
- **Mid builder (02):** builds and maintains. In mid mode, orchestrates.
- **Mid guard (02):** protects. Reviews reports and plans. Works in the same unit as the builder.
- **Senior chief (03):** joins for corporate-scale projects. In senior mode, orchestrates. Mid builder and guard execute.
- **Claude Code:** executes cycles in the cloud. It never talks to the Actor directly.

## Modes
- **Mid mode:** builder orchestrates, guard reviews.
- **Senior mode:** chief orchestrates, builder and guard execute.

## Rules
- Agents exchange information through files only: `preview_task`, `inbox_task`, `outbox_task`, `review_task`.
- Internal files are in English. The final review is in Russian.
- Every decision that is not obvious comes with its reason ("because...") in the file.
- When the builder and guard disagree, both positions are written into the task, and the orchestrator decides.

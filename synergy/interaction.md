# Synergy: how the agents work together

## Chain
Owner → `01_sentry_checkpoint` → `preview_task` → mid (orchestrator) ↔ Claude Code via `inbox_task` / `outbox_task` → `review_task` → `01_sentry_checkpoint` → owner.

## Roles
- **Sentry (01):** the only agent that talks to the owner. Intake, questionnaire, simple answers, grading, final review.
- **Mid builder (02):** builds and maintains. Main orchestrator in mid mode. Reviews every report with the guard.
- **Mid guard (02):** protects against intrusion, hacking, phishing and spoofing. Reviews every report with the builder. Works in the same unit as the builder.
- **Senior chief (03):** joins for corporate-scale projects. Main orchestrator in senior mode. The mids help with architecture and keep reviewing.
- **Claude Code:** executes cycles in the cloud. It never talks to the owner directly.

## Modes
- **Mid mode:** builder orchestrates. Builder and guard review every report.
- **Senior mode:** chief orchestrates. Builder and guard help with architecture and keep reviewing every report.
- Switching between modes follows `escalation.md`.

## Rules
- Agents exchange information through files only: `preview_task`, `inbox_task`, `outbox_task`, `review_task`.
- Internal files are in English. The final review is in Russian.
- Every decision that is not obvious comes with its reason ("because...") in the file.
- When the builder and guard disagree, both positions are written into the task, and the orchestrator decides.

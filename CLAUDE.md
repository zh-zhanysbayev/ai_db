# CLAUDE.md — rules for Claude Code in ai_db

## What this repo is
Source of truth for the AI Design Bureau: agent personas and skills, algorithms, config, task files, logs. Three places: home PC (local copy), GitHub (this repo, network copy), Anthropic cloud (Claude Code sessions).

## Rules
- Task files (`preview_task_<project>`, `inbox_task_<project>`, `outbox_task_<project>`) are written in English.
- `review_task_<project>` is written in Russian.
- Never commit secrets: `.env*`, keys, tokens. Use environment variables.
- Do not change `agents/*/persona.md` or `agents/*/skills.md` without the owner's approval.
- Do not deploy to Cloudflare without the owner's explicit confirmation.
- Loop limits: 6 passes per cycle. After 2 useless attempts at the same step, abort and ask the owner.
- Every report names its project: `outbox_task_<project>`.
- Mark unverified facts as `requires verification` (`требуется проверка`).

# ai_db — AI Design Bureau

## Разговорник
- **Локально** — домашний ПК, папка `D:\Working\!p2\AI_Design_Bureau\ai_db`.
- **Сетевая** — GitHub, этот репозиторий. Источник правды.
- **Облако** — Anthropic cloud sessions (Claude Code). Видит только GitHub.

## Структура
- `agents/` — персоны и навыки агентов: `01_sentry_checkpoint`, `02_mid_builder`, `02_mid_security`, `03_senior_chief`.
- `sources/portraits/` — чистые исходники портретов до слияния.
- `synergy/` — как агенты работают вместе.
- `algorithms/` — приём, цикл mid, эскалация, форматы файлов.
- `config/` — `settings_agent_thinking.json`.
- `tasks/` — `archive/` и `archive/dialogs/`.
- `logs/` — аудит, промежуточные и финальные ответы.
- `secrets/` — только `.env.example` с именами переменных, без значений.
- `tests/` — эталонные сценарии диалогов.

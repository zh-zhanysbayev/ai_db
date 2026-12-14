# Test scenario: "Скриншотник" (Windows)

Reference dialogue for `agents/01_sentry_checkpoint/system_prompt.md`. Use it to test intake, simple answers, questionnaire, handover and archiving.

## Expected behaviour (checklist)
1. The sentry asks what the owner wants, one question at a time.
2. The sentry offers existing tools first (Win + Shift + S, Snipping Tool, lightweight tray utilities). A simple answer creates no task.
3. If the owner is satisfied, the session closes and the dialogue is archived to `tasks/archive/dialogs/Скриншотник_windows_<суть>.md`.
4. If the owner needs more (vertical scrolling capture, up to 5 pages), the sentry clarifies requirements, discusses the stack, names the project, writes the spec in English, records every edit, and asks: start or not.
5. Only after the owner confirms: `preview_task_<project>` is written and handed to mid. Builder works alone on a simple app with no sensitive data. Guard joins only if sensitive data appears (passwords, personal data on screenshots).
6. Windows build and tests run on the owner's PC first.

## Dialogue: good variant (no project)
- **Sentry:** Какую программу вы хотите?
- **Owner:** Видео на Mac делают скрин, выделил и всё, снимок в буфере, а у меня Windows.
- **Sentry:** Встроенный способ: Win + Shift + S. Выделяете область, результат сразу в буфере, вставка через Ctrl+V. Если нужно больше, есть лёгкие утилиты в трее.
- **Owner:** Понял, спасибо. Этого достаточно.
- **Sentry:** Сессия закрыта. Диалог в архиве.

## Dialogue: working variant (project)
- **Owner:** Что из встроенного умеет делать длинные вертикальные скрины?
- **Sentry:** «Ножницы» захватывают только видимую область. Для веб-страниц есть функция браузера. Для остального можно записать видео и взять кадр.
- **Owner:** Хочу как «Ножницы», вертикально, до 5 страниц. Можно использовать чужой движок или свой, главное, чтобы программа была лёгкой. У меня есть Claude Code.
- **Sentry:** [clarifies requirements, proposes stack, names the project, writes the spec in English, asks: start or not]

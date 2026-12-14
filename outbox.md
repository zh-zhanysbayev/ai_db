# outbox

Отчёты Claude Code после выполнения задач. Язык: English. Читают mid-агенты (при сложном проекте — senior).

Формат записи:

## REPORT-<id> (ref: TASK-<id>)
- Status: success | partial | failed
- Branch: <ветка с результатом>
- Summary:
  <что сделано, что проверено, что осталось>

# Algorithm: intake (sentry side)

1. Receive the request from the owner.
2. **Simple request** (fact, weather, explanation): answer it directly. No task is created.
3. **Project request:**
   - Run the questionnaire, one or two questions at a time.
   - Do not invent answers for the owner. Ask for anything missing.
   - Record every change made during the questionnaire, in a separate column.
4. Grade the project's scale: `mid` (small and medium business) or `senior` (corporate scale). Recommend `senior` if the scale requires it. The owner decides.
5. When the owner confirms the spec, write `preview_task_<project>` (format: `file_formats.md`).
6. Dispatch to `mid` happens only after the owner's confirmation.
7. When the loop completes, write `review_task_<project>` in Russian and pass it to the owner.

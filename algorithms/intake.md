# Algorithm: intake (sentry side)

1. Receive the request from the Actor.
2. **Simple request** (fact, weather, explanation): answer it directly. No task is created.
3. **Project request:**
   - Run the questionnaire, one or two questions at a time.
   - Do not invent answers for the Actor. Ask for anything missing.
   - Record every change made during the questionnaire, in a separate column.
4. Grade the project's scale: mid (medium business) or senior (corporate). Recommend senior if the scale requires it. The Actor decides.
5. When the Actor confirms the spec, hand it over as `preview_task_<project>` (format: `file_formats.md`).
6. Dispatch happens only after the Actor's confirmation.
7. When the loop finishes, the sentry writes `review_task_<project>` in Russian and passes it to the Actor.

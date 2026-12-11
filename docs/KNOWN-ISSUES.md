# Known issues

Bugs found but not yet fixed. Add one entry per issue; remove it in the change
that fixes it (Git keeps the history).

## KI-001: History says "0 of 1 days completed"
- **Found:** 2026-12-11, PR #7 review (introduced in slice 5, US-08 AC3)
- **Where:** `src/HabitTracker.Web/Pages/HabitHistory.razor`, the
  `month-progress` line ("X of Y days completed")
- **Problem:** "days" is always plural, so a month with one active day (e.g. a
  habit created today) reads "0 of 1 days completed".
- **Expected:** "0 of 1 day completed" when Y is 1.
- **Severity:** minor wording; no data or accessibility impact.
- **Suggested fix:** pluralise on Y. After PR #7, the page's `Days()` helper can
  do this. Add a bUnit test for a one-day month.

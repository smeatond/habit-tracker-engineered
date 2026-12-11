# ADR-0011: Habit statistics

- **Status:** Accepted
- **Date:** 2026-12-11

## Context
Slice 6 adds each habit's statistics (US-09). The spec lists what to show but
not where, or what to do with completions stored after today, which can be left
behind when the device clock goes back (ADR-0002).

## Decision
- All four statistics (current streak, longest streak, completion rate, total
  completions) are shown on the habit's History page (ADR-0010), above the
  month calendar. Each habit's row on Today also shows its current streak
  (e.g. "4-day streak"). These were the product owner's choices.
- On Today the streak sits inside the toggle button but is hidden from its
  accessible name and given as its description (`aria-describedby`), so the
  button's name doesn't change when it's pressed. On narrow screens it wraps
  below the habit's name. A habit that isn't active yet (the clock went back
  to before its creation, US-03 AC7) shows no streak, because its row is
  disabled.
- Every statistic counts only days up to today, the same way the calendar shows
  days after today as future rather than done. The product owner chose this.
  The stored completions are kept and count again once the clock catches up.
- The completion rate rounds halves up, like the week view's percent, and shows
  "—" (read as "no days to count yet") when nothing can be counted.
- Statistics are worked out from the habit log on every render rather than
  stored, so they can't drift from the data and need no data-shape change.

## Consequences
- Statistics update after any toggle on Today, This week or History (US-09 AC5)
  with no extra code.
- Working them out on every render is quick for one person's history (a few
  thousand completions at most). If it ever isn't, they can be cached per log.

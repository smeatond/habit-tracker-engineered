# ADR-0014: Pausing habits

- **Status:** Accepted
- **Date:** 2027-01-01

## Context
US-11 lets a habit be paused and resumed. Paused days without a completion
aren't active days (Decision 7), so every count, rate and streak must know which
past days were paused, not just whether the habit is paused now. The stored data
shape changes, which needs a migration (`CLAUDE.md` data rules, ADR-0012).

## Decision
- **Pause periods, not a flag.** A pause is a
  `PausePeriod(HabitId HabitId, DateOnly Start, DateOnly? End)`. `End` is the
  day it was resumed and isn't itself paused; `null` means still paused. A flag
  would lose which days were paused, so resuming would rewrite past stats.
- **Kept in `HabitLog`, beside completions.** `Habit` doesn't change, so habit
  identity and equality (ADR-0003) stay as they are. `HabitLog.Pause` and
  `HabitLog.Resume` return a new log and never touch completions (US-11 AC3).
  Pausing a paused habit or resuming an active one changes nothing, so a
  repeated tap is harmless. An unknown habit throws, as `Toggle` does.
- **One rule for active days.** `HabitLog` decides whether a day is active
  (created, and not paused unless completed). Today's progress, week and month
  progress, completion rate, day states, toggling and streaks all use it, so
  they can't disagree.
- **Dates that can't overlap (US-11 AC12).** A pause or resume is dated today,
  but never earlier than the habit's latest pause change. A pause is also never
  dated before the habit's creation day: if the clock has gone back that far,
  it starts on the creation day, so it's never invalid data (US-11 AC11). A
  resume on a pause's start day removes that pause (AC2). Pausing again on the
  day a habit was resumed reopens the earlier pause instead of adding a new
  period next to it, so the same history has one shape.
- **Paused habits keep their streak on Today.** ADR-0011 shows every habit's
  current streak on its Today row, and US-11 AC9 keeps the streak through a
  pause, so a paused row shows it beside the "Paused" label, even though its
  toggle is disabled. Only a habit that hasn't started yet (the clock went
  back, US-03 AC7) shows no streak. The product owner chose this.
- **Future days stay "future".** A day after today in an open pause shows as
  future, not paused: the habit may be resumed before then.
- **Stored shape, version 2.** Each stored habit gets a required `pauses` list
  of `{ start, end }` (ISO dates; `end` is `null` while paused), in date order.
  Nesting them under their habit means a pause for a missing habit can't be
  written. The top level stays `{ version, habits, completions }`.
- **Migration.** `HabitLogJson.Read` reads version 1 as version 2 with no
  pauses, for both loading and import (ADR-0012). The next save writes
  version 2. A version 1 app that meets version 2 data already refuses it as
  newer and leaves it untouched (US-04 AC8).

## Consequences
- Statistics are still worked out on every render (ADR-0011). The longest
  streak now walks every day since creation rather than only completed days;
  that's a few thousand steps at most.
- Validation (US-04 AC6, US-10 AC3) gains the pause rules in US-11 AC11.
- The UI needs a new "paused" day state in the week grid, calendar and legend,
  and the Today toggle must use the shared active-day rule instead of
  `Habit.IsActiveOn`.

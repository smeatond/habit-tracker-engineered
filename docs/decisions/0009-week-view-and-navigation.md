# ADR-0009: Week view and navigation

- **Status:** Accepted
- **Date:** 2026-12-04

## Context
Slice 4 adds the week grid (US-06) and backfill (US-07). The spec didn't say
where the grid lives, whether today counts in "X of Y" before it's done, or
what a tap does after the date has changed while the grid was on screen.

## Decision
- The week grid is its own page at `/week`. A `Today | Week` nav in
  `MainLayout` links the pages. The current link is marked with
  `aria-current="page"` (set by `NavLink`), shown bold and underlined, not by
  colour alone. History (slice 5) and Settings (slice 7) can join this nav.
- "Active days so far" includes today, done or not (US-06 AC3). This differs
  from the completion rate (Decision 5) at the product owner's request: it
  reads more naturally ("0 of 1" on Monday morning rather than "0 of 0").
- The week is the Monday-to-Sunday week of the **displayed** date, like the
  Today view (ADR-0006). A cell tap applies to the cell's own date, checked
  against the real today. If the displayed date is out of date, the view then
  refreshes and shows the US-03 AC6 message naming the tapped date (US-07 AC4).
  The Today view's tap is the same command with the displayed date.
- Cells for days that can't be toggled (future, before creation) aren't
  buttons. Each day's state has its own shape (check, cross, thick ring,
  dashed box, dash) as well as colour, with a key below the grid.
- Toggle-button labels name only the date ("Wed 2 Dec", "Fri 4 Dec, today") and
  don't change when toggled; `aria-pressed` carries the state. The habit name
  comes from a `role="group"` labelled by the row's heading.

## Consequences
- `/week` is the first deep link. The GitHub Pages `404.html` fallback (see
  `CLAUDE.md`) must be in place when deployment is set up.
- A completion stored for a day after today (clock went back) shows as
  "upcoming" and isn't counted, matching how stats ignore future days.
- Week and completion-rate stats can disagree by one day while today is
  undone. That's intended.

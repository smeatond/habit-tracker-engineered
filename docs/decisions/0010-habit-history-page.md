# ADR-0010: Habit history page

- **Status:** Accepted
- **Date:** 2026-12-11

## Context
Slice 5 adds a monthly calendar per habit (US-08). The spec says "when I open a
habit" but not how you open one, whether "X of Y days completed" counts today
before it's done, or how the month on screen behaves when the date changes.

## Decision
- History is its own page at `/habit/{id}`. It opens from a "History" link next
  to each habit on Today (its accessible name is "History for <name>") and from
  each habit's name in the week grid. It isn't in the main nav, because it
  belongs to one habit. These were the product owner's choices. On Today the
  link sits beside the toggle rather than in it, because the whole row is
  already the toggle button. In the week grid the name link is described as
  "Opens history" with `aria-describedby`, because hidden text or an
  `aria-label` would also rename the row's group of days, which is labelled by
  the same heading.
- An unknown id (a deleted habit or a bad link) shows "Habit not found" with a
  link to Today.
- "X of Y days completed" counts active days up to and **including today**, done
  or not, like the week view (US-06 AC3, ADR-0009). The product owner chose this
  so the week and month counts read the same way.
- The month on screen isn't in the URL. The page opens on the month of the
  displayed date and follows it (e.g. into a new month at midnight) until the
  user steps to another month. Stepping back to the current month follows the
  displayed date again. Previous and Next keep it between the habit's
  creation month and the current month (`HistoryMonths`). If the clock has gone
  back to before the creation month, only the current month is shown.
- Previous and Next use `aria-disabled` rather than `disabled` at the ends of
  the range, so keyboard focus isn't lost when you reach the last month. The
  month heading is a polite live region, so stepping is announced.
- Weeks start on Monday, with blank cells before the 1st. Each day is the same
  `DayCell` as the week grid (formerly `WeekCell`), showing its day of the month.
  Taps use the same toggle command, so the editable window and the date-change
  message (US-07) work the same here. Done and missed days outside the window
  are read-only and described as "done" or "missed" to screen readers.

## Consequences
- Editable days from last week, and from last month early in a month, can now be
  backfilled (this closes the gap noted under US-07).
- The browser's Back button leaves the page rather than stepping back a month,
  and a month can't be bookmarked. Moving the month into the query string later
  wouldn't change any stored data.
- `/habit/{id}` deep links also need the GitHub Pages `404.html` fallback.

# ADR-0006: App state and the storage seam

- **Status:** Accepted
- **Date:** 2026-12-04

## Context
Slice 1 doesn't save data (accepted). Slice 2 adds localStorage. Components must
not hold business logic, and US-03 AC6 needs one place that knows both the date
on screen and the real date.

## Decision
- One `HabitTrackerService` (registered in DI) holds the current `HabitLog` and
  the **displayed date**, and raises a `Changed` event that components
  re-render on.
- Every command (add, toggle) first re-checks today's date from `TimeProvider`.
  A toggle applies to the displayed date. If the real date has moved on, the
  service then updates the displayed date to the new today and shows the notice
  from US-03 AC6. If the displayed date has left the editable window, the toggle
  is ignored (still with a refresh and notice). Adding a habit always uses the
  real today as its creation date, then refreshes (US-01 AC6). Focus events
  (ADR-0001) refresh the displayed date the same way.
- The notice is a polite live region that stays until the next action or until
  it's dismissed. It isn't on a timer (WCAG 2.2.1).
- `IHabitStore` (async: `LoadAsync`, `SaveAsync`) is the storage seam.
  Slice 1 registers `InMemoryHabitStore` in `Program.cs`. Slice 2 swaps in
  `LocalStorageHabitStore`. `InMemoryHabitStore` stays for use in tests
  (moved to the test project in slice 2).

## Consequences
- Reloading loses data until slice 2.
- Slice 2 only touches `Storage/` and one line of DI registration.

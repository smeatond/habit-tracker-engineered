# ADR-0007: localStorage persistence and failure handling

- **Status:** Accepted
- **Date:** 2026-12-04

## Context
US-04 saves data in localStorage. Reading or writing can fail (blocked storage,
quota full), and stored data can be corrupt, or written by a newer version of
the app. The rule is "never lose user data silently". The answers to the slice 2
questions are written into US-04 AC6–AC10.

## Decision
- **Keys:** data in `habit-tracker.data`. Backups in
  `habit-tracker.backup.<UTC timestamp>` (names superseded by ADR-0013), one key each, never overwritten. If the
  key is already taken, a counter is added. A backup is only made if no existing
  backup has the same content.
- **Shape (version 1):**
  `{ "version": 1, "habits": [{ "id", "name", "createdOn" }], "completions": [{ "habitId", "date" }] }`.
  Dates are `yyyy-MM-dd` strings, written and read with `InvariantCulture`.
  Habits are stored in creation order (ADR-0003). `Storage/HabitLogJson` reads
  and writes this shape, using source-generated `System.Text.Json` so it
  survives trimming.
- **Validation:** checking the stored data against the domain rules is domain
  logic: `HabitLog.TryRestore` returns `null` for data that breaks them.
  Future dates are allowed (ADR-0002, US-03 AC7). A repeated
  `{ habitId, date }` is merged into one completion, not treated as corrupt:
  nothing is lost, because completions are a set (ADR-0003).
- **Store contract:** `IHabitStore.LoadAsync` returns a `LoadResult`
  (`Loaded`, `Corrupt`, `NewerVersion`, `Unavailable`), the log to start with,
  and any backups. `SaveAsync` returns `false` instead of throwing when the data
  wasn't saved.
- **The store protects the stored data itself:** `LocalStorageHabitStore`
  refuses to save (returns `false` without writing) until a load has succeeded
  with status `Loaded` or `Corrupt`. A load that is `Unavailable` or
  `NewerVersion`, or a corrupt load whose backup couldn't be written (reported
  as `Unavailable`), disables saving for the session. That way no caller can
  overwrite data that couldn't be read.
- **Warnings:** `HabitTrackerService` shows the "changes won't be saved" warning
  while saving is disabled or the most recent save failed. A later save that
  works clears it.
- **localStorage access** goes through a small JS module
  (`wwwroot/js/storage.js`: `getItem`, `setItem`, `keysStartingWith`), because
  listing backup keys needs `localStorage.length`/`key(i)`, which can't be
  reached with `IJSRuntime.InvokeAsync` alone.
- **Two tabs:** known limitation. The last tab to save wins. No `storage`
  event listener in v1.

## Consequences
- After a failed load, a user can still use the app for the session, but
  nothing they do is kept. The warning says so.
- A corrupt load in storage that is also full can't be backed up, so the
  corrupt data stays in the main key untouched and the user sees only the
  "won't be saved" warning, with no download, until space is freed.
- Backups pile up until US-10 adds a way to delete them.
- Two open tabs can overwrite each other's changes.

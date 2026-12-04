# ADR-0003: Domain model and identity

- **Status:** Accepted
- **Date:** 2026-12-04

## Context
Slice 1 needs habits and today's completions. Slice 2 will save them in the
versioned shape `{ version, habits, completions }`, so the model should match
that shape from the start.

## Decision
- `Habit` is an immutable record: `HabitId Id`, `string Name`, `DateOnly CreatedOn`.
- `HabitId` wraps a `Guid`. Names are unique, but an ID means a habit that is
  deleted and then re-created with the same name doesn't get the old
  completions back.
- Habits are kept in an ordered list and only ever appended. **List position is
  the creation order** (US-02 AC4). There's no creation timestamp: two habits
  created on the same day keep the order they were added in.
- Completions are a set of `(HabitId, DateOnly)`.
- One immutable object, `HabitLog`, holds the habits and completions. Its
  operations return a new `HabitLog`. Expected failures (invalid or duplicate
  name) come back as results, not exceptions.

## Consequences
- The saved data maps directly onto this model in slice 2.
- Reordering (out of scope for v1) would need an explicit order field and a
  data migration later.

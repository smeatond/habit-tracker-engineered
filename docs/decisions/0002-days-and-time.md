# ADR-0002: Days and time

- **Status:** Accepted
- **Date:** 2026-12-04

## Context
Streaks, completion rates and the editable window all depend on "which day is
it". Tests must be able to control the date, including across midnight, month
and year ends, and leap days.

## Decision
- A day is a `DateOnly` holding the device's local calendar date.
- Today comes only from an injected `TimeProvider`, via one extension method:
  `DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime)`.
  `TimeProvider.System` is registered in `Program.cs`.
- Never set `InvariantTimezone=true` in the Web project. In WASM that silently
  makes "local" mean UTC.
- Tests use a small hand-written `TestTimeProvider` (it overrides
  `GetUtcNow` and `LocalTimeZone`), not the
  `Microsoft.Extensions.TimeProvider.Testing` package. That avoids a new
  NuGet dependency for about 10 lines of code.

## Consequences
- Domain code takes `DateOnly today` as a parameter and has no clock of its own.
- If the device clock or time zone goes backwards, "today" can fall before a
  habit's creation date. The habit stays listed but today can't be toggled for
  it (US-03 AC7). Nothing is clamped or rewritten.

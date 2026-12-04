# ADR-0005: Culture and date display

- **Status:** Accepted
- **Date:** 2026-12-04

## Context
The Today view shows today's date (US-02 AC1). Blazor WASM can turn off culture
support (`InvariantGlobalization`) for a smaller download, but then dates can't
be formatted for the user's locale. Separately, culture settings can quietly
change behaviour if they leak into logic or saved data.

## Decision
- Keep culture support on and format **displayed** dates in the browser's culture.
- **Culture affects display only.** Two hard rules:
  1. The week always starts on **Monday**. Hard-coded, never taken from
     `CultureInfo.FirstDayOfWeek`.
  2. Stored and exported dates always use `yyyy-MM-dd` with
     `CultureInfo.InvariantCulture`, when both writing and reading.
- Both rules are also in the `CLAUDE.md` domain and data rules.

## Consequences
- A larger download than with culture support turned off (about the size of
  the ICU data).
- Tests: the week view starts on Monday when run under `en-US` (where the
  culture's first day is Sunday); saving and loading data gives the same dates
  under a non-invariant culture.

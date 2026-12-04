# ADR-0001: Browser interop boundary and "new day" detection

- **Status:** Accepted
- **Date:** 2026-12-04

## Context
`CLAUDE.md` originally allowed `IJSRuntime` only in `Storage/`. Several stories
need other browser features that .NET can't reach without JS interop:
- US-02 AC5: re-check "today" when the app regains focus.
- US-04 AC3: download the corrupt-data backup.
- US-10: download an export file and read an import file.

Options for US-02 AC5:
1. **Timer, no JS:** poll `TimeProvider` every 30–60s. Browsers slow down
   background timers, so it's only roughly "on focus", and it wakes up
   for no reason.
2. **Visibility/focus listener via JS interop:** exact, event-driven, no polling.

## Decision
- Add a `Browser/` folder in `HabitTracker.Web`. Next to `Storage/`, it is the
  only place allowed to use `IJSRuntime`. localStorage stays in `Storage/` only.
- Each feature in `Browser/` sits behind its own small interface, so components
  and services can be tested with fakes. The allowed features are:
  tab visibility/focus events, file download, and reading a file for import.
- Adding a new kind of browser feature to `Browser/` needs a new ADR.
- For US-02 AC5, use a visibility/focus listener (`visibilitychange` plus
  window `focus`), exposed as an interface with an event (e.g. `IAppFocusEvents`).
  When it fires, the app re-checks today's date from `TimeProvider`. "Today" is
  also re-checked before every user command. No timer.

## Consequences
- Detection is exact and costs nothing while the app is idle.
- A small JS module ships in `wwwroot` and must survive Release trimming.
- If the tab stays visible and focused across midnight with no interaction,
  the date on screen goes stale until the next interaction or focus change. This
  is acceptable: US-03 AC6 defines what a tap does on a stale date.
- Tests use a fake implementation of the interface. The JS wrapper itself is
  tested with a fake `IJSRuntime`.

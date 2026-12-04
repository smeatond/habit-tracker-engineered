# CLAUDE.md — Habit Tracker

A simple, mobile-friendly habit tracker. Blazor WebAssembly, runs fully in the
browser. No backend, no database, $0 hosting.
The spec is the source of truth: `docs/SPEC.md` (user stories + acceptance criteria).
Architecture decisions live in `docs/decisions/` (one short ADR per decision).

## Stack (do not change without an ADR)
- .NET 10 (LTS), Blazor WebAssembly **standalone** (no ASP.NET Core host).
- No component library (MudBlazor, Radzen, etc.). Plain Razor components.
- Plain CSS with custom properties + Blazor CSS isolation (`Component.razor.css`).
- xUnit for domain tests, bUnit for component tests.
- Browser localStorage for persistence, accessed only through `IHabitStore`.
- Deployed as static files to GitHub Pages.

## Commands
- `dotnet watch --project src/HabitTracker.Web` — local dev server
- `dotnet test` — run all tests (must pass before any task is "done")
- `dotnet build -warnaserror` — build with warnings treated as errors
- `dotnet publish src/HabitTracker.Web -c Release -o publish` — production build

## Solution structure
```
src/
  HabitTracker.Domain/     # class library: models, dates, streaks, stats.
                           # Pure C#. NO reference to Blazor, JS interop or storage.
  HabitTracker.Web/        # Blazor WASM app
    Components/            # reusable components
    Pages/                 # routable pages
    Storage/               # IHabitStore + LocalStorageHabitStore. The ONLY code
                           # that touches localStorage.
    Browser/               # Small wrappers over other browser features, each
                           # behind an interface: tab visibility/focus events,
                           # file download, file read for import.
    wwwroot/
tests/
  HabitTracker.Domain.Tests/   # xUnit
  HabitTracker.Web.Tests/      # bUnit + storage/browser tests (with a fake IJSRuntime)
docs/
```

## Workflow rules
1. **Spec first.** Before writing code, find the story in `docs/SPEC.md`. If the
   behaviour you need isn't specified or is ambiguous, STOP and ask. Do not guess.
2. **Work in thin slices.** One story at a time, end to end. Don't scaffold
   features that aren't in the current story.
3. **Tests first for domain logic.** Write failing xUnit tests for every
   acceptance criterion that involves dates, streaks or statistics, then implement.
4. **Small diffs.** Keep each change focused. Don't refactor unrelated code
   in the same change.
5. **Explain trade-offs.** If you make a design choice the spec doesn't cover,
   state it in your summary and propose an ADR.
6. **No new NuGet packages** without asking first and justifying why.

## Engineering principles
- **KISS / YAGNI:** write for the next human reader. No new base classes,
  factories or config layers for a single use.
- **DRY:** reuse existing helpers before writing new ones; search the repo
  first. If a change would duplicate logic, extract it, but only within the
  scope of the task.
- **SOLID:** one responsibility per class or method. Depend on interfaces
  injected through the constructor, not concrete classes. Only inherit when the
  subclass is fully substitutable; never throw `NotImplementedException` for
  inherited members.
- **Self-documenting code:** clear names over comments. Comments explain why,
  never restate what.
- No commented-out code (delete it; Git keeps history), debug output or
  leftover TODOs in the final diff.
- Handle errors explicitly. Never swallow exceptions or add empty catch blocks.
- No magic numbers: use named constants with units (e.g. `MaxNameLength`,
  `EditableWindowDays`).
- NuGet lock files are enabled (`packages.lock.json`). When a package is
  approved, commit the updated lock file with it.
- Don't edit generated files or existing data-shape migrations; add a new
  migration instead.

## C# conventions
- Nullable reference types enabled. Warnings are errors.
- Use `record` types for domain models; keep them immutable.
- Business logic goes in `HabitTracker.Domain` or services, **not** in `.razor`
  files. Components handle display and events only.
- Use `async`/`await` all the way. Never use `.Result` or `.Wait()`.
- Register services in `Program.cs` via DI. Components get dependencies with `@inject`.

## Domain rules (these are decisions, not suggestions)
- A "day" is the device's **local calendar date**, represented as `DateOnly`.
  Never store or compare days as `DateTime` timestamps.
- Never call `DateTime.Now`/`DateTime.Today` directly. Inject `TimeProvider`
  and derive today's local `DateOnly` from it, so tests can control the date.
- **Streak** = consecutive completed days ending today, or ending yesterday if
  today isn't completed yet. An uncompleted today does not break the streak.
- **Completion rate** = completed days ÷ active days before today, plus today
  only if completed. Show "—" if the denominator is 0.
- The week always starts on **Monday**. Hard-code it; never use
  `CultureInfo.FirstDayOfWeek`.
- Culture affects display only. Stored and exported dates always use
  `yyyy-MM-dd` with `CultureInfo.InvariantCulture`.
- Deleting a habit asks for confirmation and removes its history. (Change only
  via the spec.)
- Users can toggle completion for today and backfill the past 7 days. No
  future dates.

## Data rules
- Data shape is versioned: `{ version, habits, completions }`, serialised with
  `System.Text.Json`. Dates stored as ISO `yyyy-MM-dd` strings.
- Any change to the data shape requires a migration and a test that migrates a
  sample of the previous version.
- Never lose user data silently. If stored data is corrupt, keep a backup copy
  and show an error. Never overwrite it.
- Export/import as JSON must always work. Validate imports before saving.
- Validate and trim habit names (1–50 chars). Trim removes whitespace and
  zero-width (Unicode Cf) characters from both ends only; otherwise store the
  name exactly as typed. Duplicate check: trimmed names compared with
  `StringComparison.OrdinalIgnoreCase`, no other normalisation (ADR-0004).
- Never render user text with `MarkupString`. Rely on Razor's default encoding.

## UI rules
- Mobile first: design for 375px wide, then scale up.
- Tap targets ≥ 44×44px.
- Accessible: semantic HTML, labelled controls, works by keyboard, visible focus,
  WCAG AA contrast. Don't rely on colour alone to show state.
- Respect `prefers-reduced-motion` and `prefers-color-scheme`.
- Show a proper loading screen while the WASM runtime downloads (replace the
  default "Loading..." in `index.html`).
- Keep it simple. No feature the spec doesn't ask for.

## Performance / deployment rules
- Keep IL trimming enabled for Release builds; don't disable it to fix warnings.
  Fix the cause.
- Do not enable AOT compilation without an ADR (it increases download size).
- GitHub Pages deployment must handle: correct `<base href>` for the repo path,
  a `.nojekyll` file, and a `404.html` fallback so deep links work.

## Definition of done
A task is done only when:
- [ ] Every acceptance criterion for the story is met
- [ ] `dotnet build -warnaserror` and `dotnet test` pass
- [ ] New domain logic has tests, including edge cases (month/year boundaries,
  leap day, empty data, first day of a habit)
- [ ] New components with logic have bUnit tests
- [ ] Checked at 375px and desktop widths
- [ ] Summary written: what changed, any decisions made, anything left out

## Never
- Add a server project, API, database, analytics, tracking or any paid service
- Use `IJSRuntime` outside `Storage/` and `Browser/`, or localStorage outside `Storage/`
- Add a new kind of browser feature to `Browser/` without an ADR
- Put business logic in `.razor` files
- Mark a task done with failing or skipped tests
- Silently change behaviour defined in the spec
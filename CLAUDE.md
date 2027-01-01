# CLAUDE.md — Habit Tracker

A simple, mobile-friendly habit tracker. Blazor WebAssembly, runs fully in the
browser. No backend, no database, $0 hosting.
The spec is the source of truth: `docs/SPEC.md` (user stories + acceptance criteria).
Architecture decisions live in `docs/decisions/` (one short ADR per decision).
Known bugs not yet fixed are tracked in `docs/KNOWN-ISSUES.md`.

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
- Deploy: push to `main`; `.github/workflows/deploy.yml` tests, publishes and
  deploys to GitHub Pages (ADR-0013). Don't commit the Pages base path to `index.html`.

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
                           # file download, modal dialogs. (Import files are
                           # read with Blazor's InputFile, ADR-0012.)
    wwwroot/
tests/
  HabitTracker.Domain.Tests/   # xUnit
  HabitTracker.Web.Tests/      # bUnit + storage/browser tests (with a fake IJSRuntime)
docs/
.github/workflows/deploy.yml  # GitHub Pages deployment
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
7. **Stay in scope.** No drive-by refactors, renames or reformatting of code you
   didn't otherwise change. If you spot something worth fixing, list it in your
   summary instead.
8. **Don't invent APIs.** Check that a method, package or config key exists in
   this repo or its pinned package versions before using it.
9. **Branches.** Work on a branch per slice or change. Commit to `main` only
   when asked. Commit and push only when asked.
10. **Keep this file accurate.** If a change makes anything here wrong (project
    layout, commands, rules), update it in the same change and say so in your
    summary. Never relax a rule without being asked.
11. **Drafts stay local.** Text meant to be pasted elsewhere (PR descriptions,
    review findings, PR replies) goes in `private-docs/` as
    `YYYY-MM-DD-<short-topic>.md`, one file per item, as well as in the reply.
    The folder is excluded from Git; never commit it.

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
  Paused days without a completion are skipped: they neither break nor extend it.
- **Completion rate** = completed days ÷ active days before today, plus today
  only if completed. Show "—" if the denominator is 0. Paused days without a
  completion aren't active days (spec Decision 7).
- Pausing or resuming a habit never changes its completions (US-11).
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
- Weaken, skip or delete a test to make it pass. If a test seems wrong, explain
  why and ask. Bug fixes get a test that fails without the fix.
- Mock anything but boundaries (`TimeProvider`, `IHabitStore`, the `Browser/`
  interfaces, `IJSRuntime`). Never mock the class under test.

## Review guidelines
When asked to review a PR or diff, check it against this file and `docs/SPEC.md`.
Focus on what the compiler, analysers and tests can't catch; don't comment on
formatting.

**Scope**
- Review the changes, not the existing code. Findings must be about lines the
  change adds, changes or removes, or code it breaks (callers, shared components).
- If the change triggers or worsens an existing bug, it's the change's problem.
- Other existing problems: minor ones in touched files go under **Existing
  issues** for a follow-up; ones in untouched files are ignored. Data-loss or
  security risks anywhere go under **For the reviewer**, last, untagged. Rare.
- **Re-reviews** check the fixes and what they touch. Don't do a fresh full pass
  unless asked; raise new issues in code unchanged since the last review only if
  they meet the [Required] bar.

**Check in this order:** acceptance criteria (met? scope creep?), data safety
(anything that could lose or corrupt stored data), correctness, accessibility
(UI rules above), tests, standards in this file.

**Tags**
- **[Required]**: must be fixed before merge. Only for: an unmet acceptance
  criterion; a bug a user can plausibly hit in normal use; any risk of losing or
  corrupting user data; an accessibility failure against the UI rules; a broken
  rule in this file; failing, skipped or weakened tests. For each one, state the
  realistic user scenario. If you can't describe one, it isn't [Required].
- **[Optional]**: a real improvement the author may skip. This includes rare
  edge cases (e.g. ones that need the clock to change, or two midnights to pass,
  while the app is open), hardening for future slices, and small cleanups.
- **[Question]**: something you need explained before you can judge it.
- **Never [Nitpick].** Personal preference is for human reviewers; if a comment
  is only taste, leave it out. Don't report theoretical issues that can't occur
  here (e.g. thread races in single-threaded Blazor WebAssembly).

**Output**
- Rank findings by real-world impact. Each one: tag, file and line, the problem,
  a suggested fix. Write it so it can be pasted as a PR comment as-is.
- If there's nothing to flag, say so. Don't pad with praise.
- Report findings to the person, not the PR. Never post comments, approve,
  merge or push during a review unless explicitly asked in this session.
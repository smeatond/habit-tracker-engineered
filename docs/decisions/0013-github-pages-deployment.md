# ADR-0013: Deploying to GitHub Pages and namespacing storage keys

- **Status:** Accepted
- **Date:** 2026-12-11

## Context
The spec says to host on GitHub Pages for $0. CLAUDE.md says the deploy must
set the right `<base href>` for the repo path, add `.nojekyll`, and add a
`404.html` fallback so deep links work. The app is served at
`https://smeatond.github.io/habit-tracker-engineered/`. Every Pages site of an
owner shares the `smeatond.github.io` origin, so they also share one
localStorage. The ADR-0007 keys (`habit-tracker.data`,
`habit-tracker.backup.*`) are generic enough that another app on that origin
could use them too.

## Decision
- **Deploy with GitHub Actions** (`.github/workflows/deploy.yml`), not a
  `gh-pages` branch. Every push to `main` restores in locked mode, builds with
  warnings as errors, runs the tests, publishes in Release, and deploys
  `publish/wwwroot`. If a step fails, nothing is deployed.
- **Pin the exact SDK** in `global.json` (`rollForward: disable`). The SDK
  decides the implicit package versions in the lock files and the WebAssembly
  runtime shipped with the app. With roll-forward, CI picked up whatever newer
  SDK the runner had, and the locked restore failed (NU1004). Moving to a new
  SDK is now a deliberate change: update `global.json` and regenerate the lock
  files in the same PR.
- **Fix the base path in CI only.** The workflow changes `<base href="/" />`
  to `/<repo name>/` in the published `index.html`, and the step fails if
  that replacement didn't happen. The source keeps `/`, so `dotnet watch`
  works as before.
- **Deep links:** the published `index.html` is copied to `404.html`. Pages
  serves it for any unknown path, and the Blazor router shows the right page.
- **`.nojekyll`** is added so Pages serves `_framework/` as is.
- **Storage keys** (supersedes the key names in ADR-0007): data in
  `smeatond.habit-tracker-engineered.data`, backups in
  `smeatond.habit-tracker-engineered.backup.<UTC timestamp>`. The GitHub owner
  and repo name together are unique on the shared origin. A test pins the
  exact values, because changing a key would leave users' data behind under
  the old one.
- **No migration from the old keys.** The app has never been deployed, so
  data under the old keys only exists on developers' `localhost`.

## Consequences
- Pages must be set to **Source: GitHub Actions** in the repo settings, and the
  repo must be public to stay on the free plan.
- A deep link returns HTTP 404 before the app loads. Users don't see it, but
  search engines would. That doesn't matter for this app.
- Data saved on `localhost` before this change no longer shows. To keep it,
  export it on the old version and import it on the new one.
- Renaming the repo or moving it to another owner changes the URL, and so the
  origin. Data doesn't move with it; users would need to export and import.

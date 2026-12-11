# ADR-0012: Settings page, export/import and deleting backups

- **Status:** Accepted
- **Date:** 2026-12-11

## Context
US-10 adds export, import, a plain statement of where data is stored, and a way
to delete corrupt-data backups (US-04 AC7). The spec calls this "the settings
area" but doesn't say where it is, how an import file is read, or whether
backups are deleted one at a time. ADR-0001 planned a `Browser/` wrapper for
reading the import file.

## Decision
- **Settings page:** a new `/settings` page, linked from the main nav as
  "Settings", holds everything in US-10. The corrupt-data message links to it
  ("you can delete backups in Settings"), except on the Settings page itself.
- **Export** writes the stored data shape (`HabitLogJson.Write`), so an export
  is exactly what an import reads. `DataExporter` downloads it through the
  existing `IFileDownload`.
- **Reading the import file** uses Blazor's built-in `InputFile` component,
  not a new `Browser/` wrapper. It needs no JS interop of our own and no new
  package, and `IBrowserFile` is already an interface that tests can fake. This
  replaces the "reading a file for import" part of ADR-0001.
- **Import checks** go through `HabitLogJson.Read`, the same code as loading,
  so an import can never save data the app would later treat as corrupt
  (US-04 AC6). A newer version gets its own message. Files over
  `ImportFileReader.MaxFileBytes` (5 MB, about what localStorage holds) are
  rejected without being read.
- **Confirming an import** is shown in the page, not as a modal: choosing a
  file changes nothing, and focus moves to the summary. It names the file and
  says how many habits and completions it has ("1 habit" for one), and that the
  current data will be replaced.
- **Older versions (US-10 AC4):** version 1 is the only data version so far, so
  there is nothing to migrate yet. When a migration is added, it goes into
  `HabitLogJson.Read`, which loading and import both use.
- **Deleting backups:** one "Delete backups" button deletes every backup shown,
  after one confirmation. It reuses the modal from ADR-0008, which was moved out
  of `DeleteHabitButton` into a shared `ConfirmDeleteButton`. The store deletes
  only the backups it was given, so a backup made since in another tab is kept.
- **Deleting after a corrupt load:** until the first save, the corrupt data is
  still in the data key, and the next load would back it up again. So if this
  session's load was corrupt, the current data is saved first, replacing it.
  That's safe because its only other copy is the backup being deleted. If the
  save fails, nothing is deleted.

## Consequences
- The nav has three links; they still fit at 375px.
- The file picker's button is styled by the browser, so it looks slightly
  different on each platform.
- An import while saving is disabled (US-04 AC4, AC8) shows the imported data
  for the session with the existing "changes won't be saved" warning, and
  leaves the stored data untouched.

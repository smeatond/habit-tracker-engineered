# ADR-0008: Delete confirmation as a modal dialog, behind an Edit mode

- **Status:** Accepted
- **Date:** 2026-12-04

## Context
US-05 needs a confirmation step before a habit and its history are deleted, and
a Delete action that a single accidental tap can't trigger. The spec doesn't say
how the confirmation looks or where Delete lives.

Options for the confirmation:
1. **Inline panel in the row:** plain Razor, no JS. Not modal: the rest of the
   page stays usable while it's open.
2. **Native `<dialog>` opened with `showModal()`:** the browser traps focus,
   makes the rest of the page inert, closes on Esc and adds a backdrop. Needs
   JS interop, because Blazor can't call `showModal()` itself.
3. **`window.confirm()`:** blocks the page and can't be styled or themed.

## Decision
- Use option 2. Add **modal dialogs** to the browser features allowed in
  `Browser/` (ADR-0001), behind `IModalDialog.ShowModalAsync(ElementReference)`.
- The dialog is rendered only while confirming. Closing is left to Blazor:
  removing the element also takes it out of the modal layer, so no `close()`
  interop is needed. Esc is handled with Blazor's built-in `@oncancel` event.
- Cancel is the first button, so the browser's initial focus lands on it, not on
  Delete. On Cancel or Esc, focus returns to the Delete button.
- If `showModal()` fails, the dialog is shown in place with the `open`
  attribute (not modal) and focus moves to Cancel, so deleting still works.
- Delete buttons appear only in an **Edit mode**, switched on by an "Edit"
  button next to the Habits heading ("Done" switches it off). Edit mode
  ends when the last habit is deleted. Ticking habits still works in Edit mode.
- After a delete, "Deleted "Name"." is announced politely and focus moves to
  the Habits heading, or to the page heading if no habits are left.

## Consequences
- One more small JS module (`wwwroot/js/modal-dialog.js`), tested through a fake
  `IJSRuntime` like the other `Browser/` wrappers.
- Edit mode is a UI choice the spec doesn't require. It hides destructive
  buttons in normal use. Slices 4–5 (week view, history) can reuse
  `DeleteHabitButton` if Delete is needed there.

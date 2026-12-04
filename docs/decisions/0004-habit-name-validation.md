# ADR-0004: Habit name validation and uniqueness

- **Status:** Accepted
- **Date:** 2026-12-04

## Context
US-01 requires names to be trimmed, 1–50 characters and unique
(case-insensitive). Culture-aware comparisons give different results depending
on the device's language (e.g. the Turkish "i"), and "character" can be counted
in several different ways.

## Decision
- **Stored as typed, trimmed:** remove whitespace and invisible zero-width
  characters (Unicode category Cf, e.g. U+200B, U+FEFF) from both ends. Nothing
  inside the name changes: it isn't normalised, case-folded or space-collapsed.
  `string.Trim()` alone isn't enough, because it keeps Cf characters, and those
  often come along when text is pasted from web pages.
- **Not visibly empty:** a name that is empty after trimming is rejected, so a
  name made only of zero-width characters is empty.
- **Length:** 1–50, counted as `string.Length` (UTF-16 code units) after
  trimming. This matches how browsers count characters, so the count shown in
  the input agrees with the domain rule. Emoji can count as more than 1.
- **Never cut off:** the input has no `maxlength`. Too-long names are allowed
  in the field, the count shows the user is over the limit, and Add is disabled.
  The count is always visible, and announced to screen readers only from 40
  characters up (`HabitName.LengthWarningThreshold`).
- **Uniqueness:** compare trimmed names with `StringComparison.OrdinalIgnoreCase`.
  No other normalisation. "Read"/"read", "Read"/" Read " and "Read"/"\u200BRead"
  are duplicates; "Read"/"Read 10" is not.
- The duplicate error appears when Add is pressed and clears when the name is edited.

## Consequences
- Results are the same on every device and language.
- Amended 2026-12-04 after the slice 1 code review: trimming originally used
  `string.Trim()` only, so "\u200BRead" got past the duplicate check.
- Names that look the same but are stored as different characters (e.g. é
  stored two different ways) are treated as different names. Accepted as rare.

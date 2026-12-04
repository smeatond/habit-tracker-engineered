# ADR-0004: Habit name validation and uniqueness

- **Status:** Accepted
- **Date:** 2026-12-04

## Context
US-01 requires names to be trimmed, 1–50 characters and unique
(case-insensitive). Culture-aware comparisons give different results depending
on the device's language (e.g. the Turkish "i"), and "character" can be counted
in several different ways.

## Decision
- **Stored as typed:** trim both ends with `string.Trim()`, nothing else. The
  name isn't normalised, case-folded or space-collapsed.
- **Not visibly empty:** reject names with no visible characters. Example: a
  name made only of zero-width characters, which `Trim()` doesn't remove.
- **Length:** 1–50, counted as `string.Length` (UTF-16 code units) after
  trimming. This matches how browsers count characters, so the count shown in
  the input agrees with the domain rule. Emoji can count as more than 1.
- **Never cut off:** the input has no `maxlength`. Too-long names are allowed
  in the field, the count shows the user is over the limit, and Add is disabled.
  The count is always visible, and announced to screen readers only from 40
  characters up (`NameLengthWarningThreshold`).
- **Uniqueness:** compare trimmed names with `StringComparison.OrdinalIgnoreCase`.
  No other normalisation. "Read"/"read" and "Read"/" Read " are duplicates;
  "Read"/"Read 10" is not.
- The duplicate error appears when Add is pressed and clears when the name is edited.

## Consequences
- Results are the same on every device and language.
- Names that look the same but are stored as different characters (e.g. é
  stored two different ways) are treated as different names. Accepted as rare.

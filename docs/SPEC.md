# Habit Tracker: Specification

Source of truth for behaviour. If code and this spec disagree, the spec wins
(or gets changed deliberately). See `CLAUDE.md` for engineering rules.

## Goal
A simple, visually appealing habit tracker for one person, usable on mobile and
desktop, with no backend and $0 ongoing cost.

## Definitions
| Term | Meaning |
|---|---|
| Day | The device's local calendar date (`DateOnly`). |
| Today | The current local date. Re-checked when the app regains focus or the user interacts. |
| Week | Monday to Sunday. |
| Editable window | Today and the 7 days before it. Days in this window can be toggled. |
| Active day | A day on or after the habit's creation date, not in the future, and not a paused day without a completion. |
| Paused day | A day inside one of the habit's pause periods: from the day it was paused up to, but not including, the day it was resumed (or every day from the pause on, while it's still paused). |
| Completed day | A day with a recorded completion for that habit. |
| Missed day | An active day before today with no completion. Today is never "missed". |

## Decisions
1. ✅ The week starts on **Monday**.
2. ✅ Habit names must be **unique** (case-insensitive, ignoring surrounding spaces).
3. ✅ You **can't** mark days before a habit was created, even inside the editable window. A habit's history starts on its creation date.
4. ✅ Deleting a habit is **permanent** (confirmation, no undo, no archive). Pausing (US-11) isn't an archive: a paused habit stays in every view and its history is kept.
5. ✅ Today counts toward the completion rate **only once it's completed** (same as the streak rule).
6. ✅ Renaming habits, reordering, reminders, habits that aren't daily, and sync are **out of scope** for v1.
7. ✅ A paused day without a completion **isn't an active day**: it doesn't count toward any "X of Y", percentage or completion rate, and it neither breaks nor extends a streak. A completion recorded on a paused day is kept and counts as normal.

## Out of scope (v1)
Accounts, sync between devices, notifications/reminders, habits that aren't daily
(e.g. 3× per week), editing or renaming habits, reordering habits, categories,
charts beyond what's described below.

---

## Build order
| Slice | Stories |
|---|---|
| 1 | US-01 Create habit, US-02 Today view, US-03 Mark complete today |
| 2 | US-04 Data persists |
| 3 | US-05 Delete habit |
| 4 | US-06 Weekly progress, US-07 Backfill |
| 5 | US-08 History |
| 6 | US-09 Statistics |
| 7 | US-10 Export and import |
| 8 | US-11 Pause and resume a habit |

---

## US-01: Create a habit
**As a** user **I want to** add a habit **so that** I can start tracking it.

- **AC1:** Given I'm on the Today view, when I enter "Read 10 pages" and press Add (or Enter), then the habit appears in the list and the input clears.
- **AC2:** Given I enter a name with leading or trailing spaces or invisible zero-width characters, then it's saved trimmed: whitespace and invisible zero-width characters (Unicode category Cf, e.g. U+200B) removed from both ends. Characters inside the name are kept.
- **AC3:** Given the name is empty, only spaces, or has no visible characters (e.g. only zero-width characters), then Add is disabled and nothing is created.
- **AC4:** A character count (e.g. "12/50") is always visible. Given the name is longer than 50 characters, then nothing I type or paste is cut off, the count shows I'm over the limit, Add is disabled, and I see a message that names can be at most 50 characters. The count is announced to screen readers only when I'm near the limit (40 or more characters) or over it.
- **AC5:** Given a habit "Read" exists, when I press Add with "  read ", then it isn't created and I see "You already have a habit with that name." The message clears when I edit the name. Duplicates are found by comparing trimmed names (as in AC2) with ordinal, case-insensitive comparison (`StringComparison.OrdinalIgnoreCase`), with no other normalisation, so the result doesn't depend on the device's language. Names are stored and shown exactly as typed, apart from that trimming.
    - "Read" vs "read" → duplicate.
    - "Read" vs " Read " → duplicate.
    - "Read" vs "Read 10" → not a duplicate.
    - "Read" vs "\u200BRead" (zero-width space before it) → duplicate.
- **AC6:** A new habit's creation date is today (the current date, even if the screen still shows an earlier date; the view then refreshes to the new today).

## US-02: Today view
**As a** user **I want to** see today's habits at a glance **so that** I know what's left to do.

- **AC1:** Given I have habits, then the Today view shows today's date and each habit with its completion state for today.
- **AC2:** Given I have no habits, then I see an empty state explaining how to add one, with the add-habit input clearly visible and labelled. The input is not auto-focused (avoids the mobile keyboard covering the explanation, and is better for screen readers).
- **AC3:** Given I have 5 habits and 3 are completed today, then I see "3 of 5 done". Only habits active on the date shown are counted, so a habit that can't be toggled yet (US-03 AC7) isn't included in the total.
- **AC4:** Habits are listed in the order they were created.
- **AC5:** Given the app is open past midnight, then "today" is re-checked when the app regains focus or I interact with it, and updates to the new date.

## US-03: Mark a habit complete today
**As a** user **I want to** tick off a habit **so that** my progress is recorded.

- **AC1:** Given "Read" isn't completed today, when I tap it, then it shows as completed (not by colour alone) and the progress count updates (announced politely to screen readers).
- **AC2:** Given "Read" is completed today, when I tap it again, then it is un-completed.
- **AC3:** The toggle works with mouse, touch and keyboard (Space/Enter), and screen readers announce its state.
- **AC4:** The tap target is at least 44×44px.
- **AC6:** Given the screen shows Thu 3 Dec and the date has changed to Fri 4 Dec without the view refreshing, when I tap a habit, then the tap applies to the date shown on screen (Thu 3 Dec), the view then refreshes to the new today, and I see the message "Saved for Thu 3 Dec. It's now Fri 4 Dec." If the date shown is no longer in the editable window, the tap is ignored, the view refreshes to the new today, and the message says the change wasn't saved. The message is announced politely to screen readers and stays until my next action or until I dismiss it (no timer). (Covered by tests using `TimeProvider`.)
- **AC7:** Given the device's clock or time zone moves today to before a habit's creation date, then the habit is still listed but today can't be toggled for it (Decision 3). No special message. Likewise, if the date shown is later than the real today when I tap, the tap isn't saved and the view refreshes to today with no message.

## US-04: Data persists
**As a** user **I want** my habits and completions saved **so that** I don't lose them when I close the browser.

- **AC1:** Given I created habits and completions, when I reload or reopen the app in the same browser, then everything is unchanged.
- **AC2:** Data is saved immediately after each change (no Save button).
- **AC3:** Given the stored data is corrupt or can't be read, then the app keeps the original data in a backup key, starts empty, and shows a message explaining what happened with an option to download the backup.
- **AC4:** Given storage is unavailable (e.g. blocked or full), then I see a persistent warning that changes won't be saved, and the app still works for the session.
- **AC5:** Stored data includes a version number (see `CLAUDE.md` data rules).
- **AC6:** "Corrupt" (AC3) also covers data that is valid JSON but breaks the rules: missing or malformed `version`, `habits` or `completions`; dates that aren't `yyyy-MM-dd`; invalid or duplicate habit names; duplicate habit IDs; completions for a habit that doesn't exist or before its creation date. Bad entries are never dropped silently; the whole data is treated as corrupt. A completion listed twice isn't bad: it's kept once, since the copy holds no extra information. Dates later than today are **not** corrupt (the device clock may have gone back, US-03 AC7).
- **AC7:** A backup is never overwritten. Each corrupt load that finds new content keeps it in its own backup key; loading the same corrupt content again doesn't make a second copy. While any backup exists, the AC3 message shows on every load with the option to download each backup as `habit-tracker-corrupt-backup-YYYY-MM-DD.json` (the date of the download). Deleting backups is part of US-10.
- **AC8:** Given the stored data has a **newer** version than the app understands, then the app starts empty, doesn't touch or back up the stored data, saves nothing for the session, and tells me to reload to get the latest version.
- **AC9:** Given loading fails (AC4) or a backup can't be written (AC3), then nothing is saved for the rest of the session, even if storage starts working again, so the stored data is never overwritten with a partial or empty list. The AC4 warning shows for the session.
- **AC10:** Given saving fails part-way through a session (e.g. storage full), then the change stays on screen, the AC4 warning shows, and the next change tries to save again. When a save succeeds, the warning clears.
- **Known limitation:** with the app open in two tabs, the last tab to save wins and changes made in the other tab are lost (ADR-0007).

## US-05: Delete a habit
**As a** user **I want to** remove a habit **so that** my list only has what I'm working on.

- **AC1:** When I choose Delete on "Read", then I'm asked to confirm with a message naming the habit and saying its history will be deleted.
- **AC2:** When I cancel, then nothing changes.
- **AC3:** When I confirm, then the habit and all its completions are removed and stats and views update.
- **AC4:** Delete is never triggered by a single accidental tap (it needs the confirmation step).
- **AC5:** Delete buttons are shown only in Edit mode, which I turn on with "Edit" next to the Habits heading and off with "Done". Edit mode ends when the last habit is deleted. Habits can still be ticked while editing.
- **AC6:** The confirmation is a modal dialog with Cancel first, so it gets focus rather than Delete. Cancel or Esc returns focus to the Delete button. After a delete, "Deleted "Read"." is announced politely and focus moves to the Habits heading, or to the page heading if no habits are left (ADR-0008).

## US-06: Weekly progress
**As a** user **I want to** see this week at a glance **so that** I can see how consistent I'm being.

- **AC1:** The week view shows a grid: habits as rows, Monday–Sunday of the current week as columns, with today highlighted.
- **AC2:** Each cell shows one of: completed, missed, today (not yet done), future, or before the habit was created. Each state is distinguishable without colour.
- **AC3:** Each habit row shows "X of Y" where Y is the number of active days so far this week. "So far" **includes today**, even before it's completed (so on Monday morning a habit shows "0 of 1"). This differs on purpose from the completion rate (Decision 5).
- **AC4:** The week shows an overall completion percentage across all habits for active days so far (as in AC3): total completed days ÷ total active days, as a whole-number percent rounded to nearest. If there are no active days, show "—".
- **AC5:** On narrow screens, each habit's name sits on its own line above its 7 day cells. At 375px there is no truncation and no horizontal scrolling, and every cell keeps a 44×44px tap target.
- **AC6:** The week view is its own page, reached from a "Today | Week" navigation shown on every page (ADR-0009).

## US-07: Backfill a missed day
**As a** user **I want to** tick a day I forgot **so that** my record is accurate.

- **AC1:** Given a day is in the editable window and is an active day, when I tap its cell, then it toggles completed and all stats update.
- **AC2:** Given a day is outside the editable window, then its cell isn't interactive. (This applies in History only: every day of the current week is always inside the editable window.)
- **AC3:** Future days and days before the habit's creation can't be toggled.
- **AC4:** Given the date has changed since the week was drawn, when I tap a cell, then the tap applies to that cell's date if it's still in the editable window (judged against the real today), the view refreshes to the new today, and I see the same message as US-03 AC6, naming the tapped date ("Saved for Wed 2 Dec. It's now Mon 7 Dec." or the "not saved" version).

> **Note:** Editable days from the previous week (or month) are backfilled from History (US-08 AC4).

## US-08: History
**As a** user **I want to** look back over a habit's past **so that** I can see my long-term pattern.

- **AC1:** When I open a habit, then I see a monthly calendar for the current month showing each day's state (as in US-06 AC2).
- **AC2:** I can go to previous months back to the habit's creation month, and forward up to the current month (not beyond).
- **AC3:** Each month shows "X of Y days completed" ("day" when Y is 1) for its active days.
- **AC4:** Days in the editable window can be toggled from the calendar (US-07 rules apply).

## US-09: Statistics
**As a** user **I want to** see streaks and completion rates **so that** I stay motivated.

For each habit, show:
- **AC1, Current streak:** the number of consecutive completed days ending today, or ending yesterday if today isn't completed. Today being incomplete doesn't break it.
    - Completed Mon–Thu, today is Fri (not done) → 4.
    - Completed Mon–Thu and Fri → 5.
    - Completed Mon–Wed, missed Thu, today Fri (not done) → 0.
- **AC2, Longest streak:** the longest run of consecutive completed days ever.
- **AC3, Completion rate:** completed days ÷ active days before today, plus today if completed. Shown as a whole-number percent (rounded to nearest). If the denominator is 0 (created today, not done), show "—".
    - Created 9 days ago (today is day 10), completed 6 of the previous 9 days, today not done → 6/9 = 67%.
- **AC4, Total completions:** total completed days.
- **AC5:** Stats update immediately after any toggle or backfill.
- **AC6:** Streaks are correct across month and year boundaries and leap days (covered by tests).

## US-10: Export and import
**As a** user **I want to** back up and restore my data **so that** I don't lose it if my browser is cleared, and can move it to another device.

- **AC1:** When I choose Export, then a file `habit-tracker-backup-YYYY-MM-DD.json` downloads with all habits and completions.
- **AC2:** When I import a valid backup, then I see a summary ("4 habits, 120 completions") and a warning that it replaces my current data, and nothing changes until I confirm.
- **AC3:** Given the file is invalid (not JSON, wrong shape, unknown future version), then I see an error and my data is unchanged.
- **AC4:** Given the backup is from an older data version, then it's migrated on import.
- **AC5:** The settings area tells me plainly that data is stored only in this browser on this device, and recommends exporting regularly.
- **AC6:** Given corrupt-data backups exist (US-04 AC7), then I can delete them (with confirmation), after which the US-04 AC3 message no longer shows.

---

## US-11: Pause and resume a habit
**As a** user **I want to** pause a habit for a while **so that** days I'm not doing it on purpose don't count as missed, and I keep its history.

- **AC1:** In Edit mode (US-05 AC5), each active habit has a "Pause" button next to Delete, and each paused habit has "Resume" instead. Screen readers hear the habit's name with it ("Pause Read"). No confirmation is needed, since it's easy to undo. After the tap, "Paused "Read"." or "Resumed "Read"." is announced politely and focus stays on the same button, which now shows the other action.
- **AC2:** Pausing and resuming take effect on today (the current date, even if the screen still shows an earlier date; the view then refreshes to the new today, as in US-01 AC6). A habit paused on Mon and resumed on Thu has Mon, Tue and Wed as paused days; Thu is active again. Pausing and resuming on the same day leaves no pause period, so nothing changes.
- **AC3:** Pausing or resuming never adds, removes or changes a completion. A habit can be paused and resumed any number of times; each pause is kept as its own period.
- **AC4:** A paused habit stays in every view, in creation order (US-02 AC4), and shows a visible "Paused" label (text, not colour alone) while it's paused.
- **AC5:** Paused days can't be toggled anywhere (Today, Week or History), even inside the editable window. This includes un-ticking a completion made before the pause; resume the habit to change it. Days before the pause that are still in the editable window can be toggled as normal (US-07).
- **AC6:** Given the date shown has changed since the view was drawn (US-03 AC6, US-07 AC4), when I tap a day that is a paused day, then the tap isn't saved, the view refreshes to the new today, and I see the "not saved" message.
- **AC7:** In the week grid and the History calendar, a paused day without a completion shows a new "paused" state, distinguishable from the other states without colour (US-06 AC2). A paused day with a completion shows as completed.
- **AC8:** Counts and stats use active days (Decision 7), so paused days without a completion are left out of: the Today "X of Y done" (US-02 AC3; a habit paused today counts only if today is completed), the week's "X of Y" and overall percentage (US-06 AC3–4), each month's "X of Y days completed" (US-08 AC3) and the completion rate (US-09 AC3).
    - Created 14 days ago (today is day 15), paused for 5 of the previous 14 days with no completions, 6 of the other 9 days completed, today not done → 6/9 = 67%.
    - Paused since before this week started and still paused, nothing completed this week → the week shows "0 of 0" for that habit, and it adds nothing to the overall percentage.
- **AC9:** Streaks skip paused days without a completion: they neither break nor extend a streak (US-09 AC1–2). Counting back from today, an uncompleted today is skipped (as now), paused days are skipped, completed days are counted, and the first missed day ends the streak.
    - Completed Mon–Fri, paused Sat–Tue, resumed Wed, completed Wed and Thu, today Fri (not done) → current streak 7.
    - Completed Mon–Thu, paused since Fri and still paused, today Sun → current streak 4.
    - Completed Mon–Wed, missed Thu, paused Fri–Sun, resumed Mon, completed Mon, today Tue (not done) → current streak 1; longest streak 3.
- **AC10:** Pause periods are saved immediately (US-04 AC2), included in Export, and restored by Import (US-10). The stored data version goes up by one; data and backups from the previous version are migrated with no pause periods.
- **AC11:** "Corrupt" (US-04 AC6) and "invalid" (US-10 AC3) also cover pause periods that break the rules: dates that aren't `yyyy-MM-dd`, a start before the habit's creation date, an end on or before its start, periods that overlap or aren't in date order, or a period with no end that isn't the habit's last one. Completions on paused days and pause dates later than today are **not** corrupt (the device clock may have gone back, US-03 AC7).
- **AC12:** Given the device's clock has gone back to before the start of the habit's latest pause period (or the end of it, for a habit that's been resumed), then a new pause or resume is dated that day instead of today, so periods never overlap. A resume dated on a pause's start day removes that pause (AC2).
- **AC13:** Deleting a paused habit works as in US-05 and removes its pause periods with it.

---

## Non-functional requirements
- **Responsive:** works from 375px wide up to desktop; designed mobile first.
- **Accessible:** WCAG 2.2 AA: keyboard operable, visible focus, labels, contrast, no reliance on colour alone.
- **Performance:** a custom loading screen shows while the WASM runtime downloads; after loading, interactions feel instant (< 100ms).
- **Privacy:** no analytics, tracking or network calls after load. Data never leaves the device except via Export.
- **Cost:** static hosting on GitHub Pages; $0/month.
- **Themes:** follows the system light/dark setting.
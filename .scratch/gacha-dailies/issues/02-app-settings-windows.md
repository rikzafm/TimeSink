# 02 Set a reset time in App settings (Windows)

Status: resolved
Spec: ../spec.md (Screens, App settings)
Design: `design/dailies/GameSetup.dc.html`, `GameSetupOther.dc.html`
Blocked by: 01

## Tasks
- DAILIES section in `AddAppView.AppSettings.cs`, after the Type and Background card, only while the type is Gacha.
- Track dailies switch, reset time field with − and +, and the "Counts as done when" dropdown, which reuses the look of the Type dropdown.
- Put parsing and formatting of the typed time in Core with tests: `3:00`, `03:00`, `3:00 am`, `15:30`, and rejects such as `25:00`, `3`, `abc`.
- Strings go through `AddAppStrings`, in both theme files.

## Done when
- Changing Type to anything else removes the section at once; changing back to Gacha shows the same stored values.
- An invalid time is never saved and shows the hint. Escape in the field restores the stored time without closing the screen.
- − at 00:30 gives 23:30.
- The countdown is right in both the 12 and 24 hour Windows formats.
- Light theme and all three accents look right.

## Comments
## Answer

Done 2026-12-30, uncommitted. `AddAppView.Dailies.cs`, `ResetTimeBox`, `Core/Dailies/ResetTime.cs`. Checked in the running UI on sample databases, in a copy with its own data folder, key and event names, so the installed app was not touched.

| Done when | Result |
|---|---|
| Another type removes the section, Gacha brings it back with its values | The section is built only for Gacha and the screen is rebuilt on a type change; `DailyStoreTests.Changing_the_type_away_from_Gacha_and_back_keeps_the_stored_setup` |
| An invalid time is never saved and shows the hint; Escape restores without closing | `25:00` showed "Type a time like 03:00" and the stored 05:30 stayed; Escape brought it back, the next Escape left the field, the next closed the screen |
| - at 00:30 gives 23:30 | `ResetTimeTests` |
| Countdown right in 12 and 24 hour formats | Both rendered; formats covered in `ResetTimeTests` |
| Light theme and accents | Rendered dark with Lime, Pink and Blue, and light with Lime and Blue |

- The light theme inherits its strings from the dark one, so they are only in `pulse-dark`.
- Saving goes through `AppCatalogue.ApplyChange`, the same path as a type change, so it asks for an export at once.
- - and + are off until a time is set.

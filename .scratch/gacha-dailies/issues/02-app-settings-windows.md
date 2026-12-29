# 02 Set a reset time in App settings (Windows)

Status: ready-for-agent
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

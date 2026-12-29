# 05 Reminders and the Settings section (Windows)

Status: ready-for-agent
Spec: ../spec.md (Reminders, Settings)
Design: `design/dailies/Reminders.dc.html`, `Settings.dc.html`
Blocked by: 01, 04

## Tasks
- `Core/Dailies` reminder check: a pure `Check(now)` that returns notices, with `dailies.sent` as its memory. Add the reminder cases to `shared/fixtures/dailies.json`.
- `AlertHost` runs it on the existing 30 s timer and shows the result as a tray balloon.
- Gacha dailies section in `SettingsCatalogue`, after Tracking, with the rows dimmed when off.
- Balloon click: handle `NIN_BALLOONUSERCLICK` in the Agent's tray callback, which does not handle it today. A dailies balloon opens the flyout on the Dailies screen; the other alerts open it normally.
- Carry the target screen through `FlyoutLaunchArgs` (command line and hand-off file) so cold start and standby both work. A missing value means the normal start, so an older file still parses.
- When the flyout is already showing, the click must switch it to Dailies. `OnTrayClick` toggles, so this needs its own entry in `FlyoutHost` and `FlyoutLifecycle`.
- Tray tooltip: second line from the spec, within 128 characters, updated by the same check and after an Explorer restart.

## Done when
- The reminder cases in the fixture pass, and restarting the Agent repeats nothing.
- With the clock moved in tests: off at 21:00 and back at 23:40 shows one reminder; back after every reset shows none; `dailies.remindLater` off shows none.
- Clicking works from cold, from standby, with the flyout open, and never closes it.
- With `dailies.enabled` off, no notification and no second tooltip line appear.
- Agent memory and idle CPU stay within budget, measured on the published AOT build.

## Comments

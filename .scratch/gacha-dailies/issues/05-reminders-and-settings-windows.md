# 05 Reminders and the Settings section (Windows)

Status: ready-for-human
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
## Answer

Built 2026-12-30, uncommitted. Left for a person: look at the tray tooltip, and click a real notification once. Everything else below is checked.

`DailyReminders`, `AlertHost`, `UserClock`, `FlyoutHost.OnNotificationClick`, `SettingsView.Dailies.cs`. The Agent was run as a published Native AOT build next to the installed one, with its own mutex, events, data folder and key.

| Done when | Result |
|---|---|
| Fixture cases pass; a restart repeats nothing | 30 reminder cases; the published Agent showed one reminder, and none after a restart |
| Back at 23:40 one, after every reset none, remindLater off none | Fixture `late-evening`, `evening-expired`, `late-and-remind-later-off` |
| Clicking works from cold, from standby, with the flyout open, and never closes it | All three, and a flyout that was closing at that moment, by sending the Agent the message Windows sends for a click. Not clicked by hand |
| Off: no notification and no second tooltip line | Fixture `dailies-off` |
| Memory and idle CPU | 6.5 MB private, 20.5 MB working set, 0.23% of one core over 40 s |

- The tooltip's text is covered by the fixture and set with the same call as the icon, but it was not seen on screen.
- Added at the owner's request (decision 215): a game set up after the evening time waits for the next evening, and a game never opened gets no reminder. When reminders are on but no game has been opened yet, the Next reminder tile says "None".

# 09 Reminders and the Settings section (Mac)

Status: ready-for-agent
Spec: ../spec.md (Reminders, Settings)
Design: `design/dailies/MacSettings.dc.html`, `Reminders.dc.html`
Blocked by: 07, 08
Needs a Mac to build and test

The Mac app has never shown a notification, so this is new ground there.

## Tasks
- First, a small check that `UNUserNotificationCenter` works from the bundle `mac/build-app.sh` makes, with its bundle id and signing. If it does not, stop and write what is missing here.
- Ask for permission when the first Daily is set up or a reminder is turned on, not at launch. Show the refused state in Settings, with a link to System Settings.
- Run the reminder check on a timer and on wake (`MacPowerEventHub`), after sync has had a chance to read a newer file.
- Clicking a notification opens the popover on Dailies. An open popover switches to it and does not close.
- Gacha dailies section in `SettingsView.swift`, and the tooltip on the menu bar button.

## Done when
- The evening reminder, a last call and a reminder after waking each appear once on a real Mac.
- Turning dailies off on the Mac stops them there while the PC keeps its own, and the other way round.
- `swift run`, which has no bundle, does not crash.

## Comments

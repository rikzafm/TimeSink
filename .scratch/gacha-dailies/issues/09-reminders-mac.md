# 09 Reminders and the Settings section (Mac)

Status: ready-for-human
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

## Answer

Built 2026-12-30, uncommitted. Not resolved: it needs the owner's permission, a real click, a real sleep and the PC.

**Notification check (done first): it works.** From the bundle `mac/build-app.sh` makes (`com.timesink.mac`, ad-hoc signed), started through LaunchServices, `UNUserNotificationCenter` answers with "not asked yet". Without a bundle, `current()` throws and ends the process, so `DailiesNotifier` never calls it there.

**Built**
- `DailiesNotifier`: permission, showing, clicks. It asks when a Daily is set up or a reminder is turned on, never at launch.
- `ReminderGate`: the check runs every 30 s, but waits 30 s after start and wake (5 s without sync) so sync can read a newer file, and not at all while the Mac sleeps with its display off.
- No check runs while macOS would not show the result, because a check marks what it returns as sent.
- `StatusBarController.showDailies`, the tooltip, and the Gacha dailies section with its refused and not-asked-yet states.

**Checked** with the real bundle, a sample database and the guard of ticket 07. The permission question and the final delivery to macOS were held back.

| | Result |
|---|---|
| Start with Dailies set up | Permission is not asked |
| Notification click, sent to the app's own delegate | Opens Dailies with the popover closed, open, and while it is closing |
| Late evening reminder | Handed to macOS once: "2 dailies left", "Resets: Blue Archive 12:18 pm, Honkai: Star Rail 1:18 pm." With it recorded in `dailies.sent`, a new start handed over nothing |
| Dailies off | No notification, tooltip is "TimeSink" only |
| Binary without a bundle, as `swift run` starts it | Still running after 8 s, no crash |

**Open**
- The owner answers the permission question. No question was shown and no notification has appeared on screen yet.
- An evening reminder, a last call and one after a real wake, each once.
- A person clicks a banner while the popover is open. The code leaves the popover open when the click is on Notification Center; only the click's result was tested, not the mouse click.
- Turning dailies off on one computer while the other keeps its own: `dailies.*` is never in a snapshot (tested), not tried with the PC.

**Choices**
- Notifications have no sound; the spec does not mention one.
- "Next reminder" reads "Off" when dailies or reminders are off or macOS refuses notifications, and "None" when there is nothing to remind of.
- Added at the owner's request (decision 215): a game set up after the evening time waits for the next evening, and a game never opened gets no reminder. All 30 reminder cases pass; full suite 299 of 299.

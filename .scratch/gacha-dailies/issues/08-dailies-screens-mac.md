# 08 Dailies card, screen and App settings (Mac)

Status: ready-for-human
Spec: ../spec.md (Screens)
Design: `design/dailies/MacToday.dc.html`, `MacDailies.dc.html`, `MacGameSetup.dc.html`, `CardStates.dc.html`
Blocked by: 07
Needs a Mac to build and test

## Tasks
- Card and setup card in `TodayTabView.swift`, with the quest marker drawn from the same maps.
- `DailiesView.swift`, following `AppDetailView.swift`.
- DAILIES section in `AppSettingsSheet.swift`, only while the category is Gacha, using the Mac's own controls (`TSSwitch`, `Menu`).
- Escape and back in `StatusBarController` follow decision 198.
- Compare each board with the running Mac app first. The boards were drawn from source and never checked against it. Where they differ, the app wins; note the differences here.

## Done when
- The behaviour lists in tickets 02, 03 and 04 hold on the Mac, with Mac shortcuts and the 12 hour clock text the app already uses.
- Editing a time on the Mac shows on the PC after one sync, and the other way round.

## Comments

## Answer

Built 2026-12-30, uncommitted. Not resolved: the sync line needs the real PC, and VoiceOver was not tried.

**Built**
- `DailiesCard.swift` (card, setup card, quest marker), `DailiesView.swift`, `DailySettingsSection.swift` (in `AppSettingsSheet`, only for Gacha) and `AppState+Dailies.swift`.
- Every new control has the pointer cursor, and the arrow when disabled.

**Checked**

| Behaviour | How |
|---|---|
| Ticket 02: type change, invalid time, Escape, 00:30 minus an hour, countdown | `ResetFieldTests` types into the real field; `ResetTimeTests`. Light theme and the three accents in rendered images. |
| Ticket 03: done within one refresh, scope and Games filter, folded and "Not now" after a restart, four rows and "and N more" | `DailiesStateTests`, rendered images |
| Ticket 04: tiles, lists, cells, App settings and back, decision 198 | `DailiesStateTests`, `DailiesFixtureTests`, rendered images |
| The last-hour text (more than an hour, 3600 s, 3599 s, Game day began yesterday and today) and the setup card for one game | `DailiesStateTests` |
| A game that stays keeps its Daily when the other device's history is deleted on the Devices screen | `DeviceHistoryTests.testFromTheDevicesScreen` |
| A change is exported right away | `DailiesSyncTests.testAChangedDailyIsExportedRightAway`, through `SyncHost.syncNow` as classification edits |

**Open**
- "Editing a time on the Mac shows on the PC after one sync, and the other way round": shown between the two Cores (ticket 07), not between two computers.
- "Reached and read by keyboard and screen reader": labels are set, but not tried with VoiceOver or full keyboard access.
- A real reset passing with the popover open.

**Boards against the running app** (the app won)
- Dropdowns: a macOS `Menu` draws "Gacha ⌄" without the board's box. "Counts as done when" looks like Category.
- The hourly chart card has a border. "Foreground only" and Merged apps have longer texts.
- Overlay headers use a text "‹" at the App detail position.

**Texts, the same as on Windows**
- Less than 3600 s before the reset, a game with no Session in its Game day says "Not opened since 2:00 am yesterday", as on CardStates, without "yesterday" when the Game day began today. A Play 10 minutes game that was opened keeps its own line. On the Dailies screen this line shrinks by up to 10% when it does not fit.
- The setup card for one game says "Track dailies for Blue Archive?" and "Enter when it resets, in your own time."
- Done rows say "Opened 6:20 pm on PC" without a reset time. That is how `MacDailies.dc.html` shows them.

**Differences from the boards**
- Added, because the spec gives no text: "Played 4 of 10 min · resets 2:00 am" for a Play 10 minutes game that was opened and closed too early, "1 daily done" when there is only one, and a line on the Dailies screen when no game has a time.
- Dimmed rows are at 60%, not 45%: macOS also dims disabled controls itself.

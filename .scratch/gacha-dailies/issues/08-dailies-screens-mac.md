# 08 Dailies card, screen and App settings (Mac)

Status: ready-for-agent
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

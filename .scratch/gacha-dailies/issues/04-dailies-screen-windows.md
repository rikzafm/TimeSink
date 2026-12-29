# 04 Dailies screen (Windows)

Status: ready-for-agent
Spec: ../spec.md (Dailies screen)
Design: `design/dailies/Dailies.dc.html`
Blocked by: 01, 03

## Tasks
- `DailiesView` as a flyout overlay (`FlyoutWindow.SetOverlay`), following `AppDetailView` for the header, tiles and footer.
- Open it from the card title, which now gets its "›".
- Rows open that game's App settings, and closing them returns to this screen (`ShowAppSettingsDirect` already takes a close callback).
- "Reminders" opens Settings scrolled to Gacha dailies. That section comes with ticket 05; until it lands, leave the link out.
- Escape, Alt+Left and Ctrl+1 to 5 follow decision 198.

## Done when
- The three tiles, both lists and the seven day cells match the fixture data for a game with a missed day.
- Days before the app was added are blank, not missed.
- After changing a reset time in App settings, the screen shows the new state on return.
- Every new control can be reached and read by keyboard and screen reader, and each group of day cells has a text description.

## Comments

# 04 Dailies screen (Windows)

Status: resolved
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
## Answer

Done 2026-12-30, uncommitted. `DailiesView`, wired in `FlyoutWindow`. Checked in the running UI on sample databases, in a copy with its own data folder, key and event names, so the installed app was not touched.

| Done when | Result |
|---|---|
| Tiles, lists and cells for a game with a missed day | Checked against the seeded Sessions; the rules are in the shared fixture |
| Days before the app was added are blank | Seen for a game added four days ago; fixture `added-three-days-ago` |
| New state after changing a reset time | Changed 12:05 to 04:30 and turned back: the row moved and read the new time |
| Keyboard and screen reader | Every control takes focus with a visible edge and has a name; each row's name ends in "4 of the last 7 days done". Read through the names the controls publish, not with Narrator |

- Focus and scrolling survive the refresh every 30 s and the minute countdown.
- "Today" always leads to the Today tab, also when the screen was opened from Settings over another tab.
- Closing Settings opened by "Reminders" returns to this screen.
- Next reminder: the next one if nothing more is played, so a game done now counts again after its reset. The fixture has it as `next`.

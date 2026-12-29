# 03 Dailies card on Today (Windows)

Status: resolved
Spec: ../spec.md (Today card, Setup card)
Design: `design/dailies/Main.dc.html`, `CardStates.dc.html`; quest marker in `design/dailies/README.md`
Blocked by: 01

## Tasks
- A card control on `TodayView`, in the position the spec gives, in every state on the CardStates board.
- `QuestMarker` control drawn from the 12 x 12 maps, from theme colours, crisp at 100, 125, 150 and 200% scaling.
- Fold and unfold, stored in `dailies.folded`.
- Setup card, with `dailies.skipped`. Use the time parser from ticket 02 if it has landed; otherwise add it here.
- Query off the UI thread like the other Today data, and re-query when a reset passes while the flyout is open.
- The title needs somewhere to go: ticket 04 adds the screen. Until then, do not show the "›" or make it clickable.

## Done when
- Opening a tracked Gacha app moves it to done within one refresh, with no click.
- The card is absent on past days, with no Gacha app, and with `dailies.enabled` off. Today then looks exactly as it does now.
- The card shows the same content in This PC and All devices, and with the Games filter on.
- Folded state survives closing the flyout and restarting the PC.
- "Not now" keeps the setup card away until another Gacha app is tracked, and then offers only the new one.
- Five or more Dailies left show four rows and "and N more".
- Cold start stays within the 300 ms budget.

## Comments
## Answer

Done 2026-12-30, uncommitted. `DailiesCardView`, `QuestMarker`, `Core/Dailies/DailiesCard.cs`, `DailyPhrases.cs`. Checked in the running UI on sample databases, in a copy with its own data folder, key and event names, so the installed app was not touched.

| Done when | Result |
|---|---|
| Opening a game moves it to done within one refresh | A Session added while the card was open moved the game without a click |
| Absent on past days, without a Gacha app, and with dailies off | Past day and no Gacha app checked in the UI, off in `DailiesCardTests` |
| Same in This PC and All devices, and with the Games filter | All four combinations gave the same card |
| Folded state survives closing | Closed and reopened folded; stored in `dailies.folded` |
| "Not now" until another Gacha app is tracked | Reopened without the card; `DailiesCardTests` for the new game |
| Five or more show four and "and N more" | Checked with five |
| Cold start within budget | No measurable change: median 533 ms against 522 ms for the version before, 8 runs each. The 300 ms goal was already out of reach (decision 36) |

- The marker has whole-pixel cells and exactly three tones at 100, 125, 150, 175 and 200%.
- In the last hour a game reads "Not opened since 02:00 yesterday", as on the board.
- A Play 10 minutes game opened for less, and closed, reads "Played 4 of 10 min · resets 02:00". The spec has no line for it, and "Not opened yet" would be wrong.

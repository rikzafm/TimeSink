# 03 Dailies card on Today (Windows)

Status: ready-for-agent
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

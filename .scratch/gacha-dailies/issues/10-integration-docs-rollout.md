# 10 Integration, docs and rollout

Status: ready-for-human
Spec: ../spec.md
Blocked by: 02, 03, 04, 05, 06, 08, 09

## Tasks
- Add the final decisions to `docs/decisions.md`, starting at the next free number: detection from Sessions, that a game still open across a reset counts as done, the fixed snapshot schema version, and the reminder rules.
- Update `implementation.md` (schema, settings keys, Settings sections, Today) and `README.md`.
- Add a Dailies checklist to `docs/manual-tests.md`: a real reset passing with the flyout open, a reminder while a game is full screen, the PC off at reminder time, the Mac asleep at reminder time, both computers on, one side switched off, and sync switched off.
- Run that checklist on a real PC and Mac for at least two resets.
- Install the PC build first with the Mac still on the old version, and check that sync keeps working both ways. Then update the Mac.

## Done when
- The checklist is filled in with dates, and no reminder was missed or repeated in the two days.

## Comments
## Answer

Docs done 2026-12-30: decisions 205 to 211, `implementation.md` (schema, settings keys, Today, Settings), `README.md` and the Dailies checklist in `docs/manual-tests.md`.

Open, for a person:
- Install the PC build first with the Mac on the old version, check sync both ways, then update the Mac. The previous Core was shown to accept a new snapshot (ticket 06), not two real computers.
- Run the checklist for at least two resets. It also covers what tickets 05, 08 and 09 leave open: the tray tooltip, a real click on a notification, the Mac's permission question, sleep and wake.
- Once a new build has opened a database it is version 6, and the version before refuses to open it. The automatic backup from before the update is the way back.

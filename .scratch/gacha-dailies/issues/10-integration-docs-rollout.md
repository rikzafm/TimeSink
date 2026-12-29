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

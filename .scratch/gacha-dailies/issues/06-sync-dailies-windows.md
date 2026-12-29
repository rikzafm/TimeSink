# 06 Share reset times through sync (Windows and the format)

Status: resolved
Spec: ../spec.md (Data, Sync)
Blocked by: 01

## Tasks
- `SyncWriter` writes the optional `app_dailies` table for every row whose app can be named by device, path and bundle id, including rows set here for the other device's apps.
- `SyncReader` applies it, last write wins, ignoring unknown apps and invalid values, in the same transaction as the rest. A snapshot without the table is normal.
- Saving a Daily asks for an export right away. Decision 202 says classification edits do this: check how, and use the same path.
- Document the table and the fixed schema version in `shared/sync-format.md`. While there, correct the lines that contradict the code (section 4 says `schema_version` is 4).

## Done when
- Round trip: a reset time set on A appears on B. A newer edit on B wins on A. Importing the same file twice changes nothing.
- Neither device rewrites `updated_utc` on import, checked over several rounds.
- The previous release's reader accepts a new snapshot, tested against a snapshot with the extra table and the old read path.
- `dailies.*` settings are never in a snapshot.
- A game done on the other device shows as done, with that device's name.

## Comments
## Answer

Done 2026-12-30, uncommitted. Optional `app_dailies` in `SyncWriter` and `SyncReader`; format in `shared/sync-format.md` 4.2 and 4.3.

| Done when | Result |
|---|---|
| Round trip, newer edit wins, same file twice changes nothing | `DailiesSyncTests` |
| `updated_utc` never rewritten | `Several_rounds_change_nothing_more_and_no_device_rewrites_the_time_of_a_change` |
| The previous release's reader accepts a new snapshot | Core of commit 18805b8 (database version 5) read a file written by this version: Success, and its app arrived |
| `dailies.*` never in a snapshot | `Settings_are_never_in_a_snapshot` |
| Done on the other device shows done with its name | `A_game_opened_on_the_other_device_is_done_and_names_that_device` |

- `SyncReader` now compares with `CurrentSchemaVersion`, not with the latest migration.
- `SyncHost` also notices a changed Daily by itself, in case the request for an export is missed.

# 06 Share reset times through sync (Windows and the format)

Status: ready-for-agent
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

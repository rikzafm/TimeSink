# 01 Dailies in Core: data, Game day and detection (Windows)

Status: ready-for-agent
Spec: ../spec.md (Terms, Rules, Data)
Blocked by: none

Everything the screens and reminders need, with no UI. Also stops M006 from breaking sync.

## Tasks
- Add the spec's terms to `GLOSSARY.md`.
- `M006_AppDailies`: the table, and delete settings starting with `SyncReader.FingerprintKeyPrefix`. Add it to `Migrator.Shipped`.
- **In the same change**, make `SyncWriter` use `SyncManifest.CurrentSchemaVersion` (5) for both the manifest and the snapshot's `user_version`, instead of the latest migration. Otherwise a Mac without the update rejects every PC file.
- Update tests that expect the database to be at version 5.
- New `Core/Dailies`: read and write a group's Daily (newest `updated_utc` among members wins, writes go to the Main app), and a query that takes `now`, the zone and the database and returns each Daily with its name, state, playing-now progress, device that did it, next reset and last seven Game days. Build on `AppGroups`, `UsageDays` and `LocalDays.AtTime`; do not add a second way to cut Sessions.
- Add the settings from the spec to `Setting.cs`.
- Merge restore copies `app_dailies` (spec, Data).
- Create `shared/fixtures/dailies.json` with the detection cases listed under Testing, document it in `shared/fixtures/README.md`, and run it from `SharedFixtureTests.cs`.

## Done when
- The fixture passes, and so does the full existing test suite.
- A game left open across its reset is done under Open the moment the reset passes, and a game closed before it is not.
- A version 5 database migrates with its data intact, and running the migration twice is safe.
- A test shows that a snapshot written after M006 has `schemaVersion` 5 in the manifest and `user_version` 5.
- Merging, unmerging and "make main" keep the group's reset time.

## Comments

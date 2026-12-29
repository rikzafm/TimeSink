# 01 Dailies in Core: data, Game day and detection (Windows)

Status: resolved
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

## Answer

Done 2026-12-30, uncommitted on `master`. Core only: nothing is visible in the app yet.

**Built**
- `Core/Dailies`: `DailyStore` (read and write a group's `DailySetup`), `GameDays`, and `DailiesQuery`, which returns a `DailiesResult`. `DailiesQuery.Run(context)` is for the views; the overload on an open connection with `days: 1` is for the reminder check and reads only Sessions since the earliest Game day start.
- `M006_AppDailies`, together with `SyncWriter` using `SyncManifest.CurrentSchemaVersion` (5) in both places.
- Merge restore copies `app_dailies`, newer row wins. `DeleteDeviceHistory` clears the table too, or its foreign key would block the delete.
- The seven `dailies.*` settings, the glossary terms, and `shared/fixtures/dailies.json` (33 cases) with its format in the fixtures README.

**Checked**

| Done when | Result |
|---|---|
| Fixture and full suite pass | 33 of 33 cases; full suite 1266 of 1266 (1197 before). One earlier full run had a failure in `IpcPipeTests.A_set_icon_request_from_the_UI_reaches_the_agent`; it did not repeat in the next full run or in five runs of that class, and this ticket does not touch IPC. |
| Open across the reset is done at once, closed before it is not | `open-across-the-reset` (now = the reset itself), `closed-at-the-reset` |
| Version 5 migrates with its data, twice is safe | `M006AppDailiesMigrationTests` |
| Snapshot after M006 has 5 in the manifest and `user_version` | `A_snapshot_written_by_a_migrated_database_still_has_schema_version_5` |
| Merge, unmerge and make main keep the reset time | `DailyStoreTests`. See the first note below. |

Breaking five rules on purpose (open at the reset, ended at the reset, device overlap, added at a reset, exactly 600 s) made the matching fixture case fail each time. The UI builds, and the Agent publishes as Native AOT without warnings.

**Notes for later tickets**
- Rows never move (spec), so a reset time stays with the app it was set on. After "make main" and then unmerging the old Main app, the old one keeps the time and the new Main app has none until it is set.
- Play 10 minutes counts an overlap once across devices too, as the spec says. Other per-app totals on Windows add time across devices (decision 168). The case `devices-overlap` fixes this for the Mac.
- "Opened" shows this device's own first Session when it has one, otherwise the other device's.
- `SyncReader` compares with `CurrentSchemaVersion` since ticket 06.
- Found here and fixed afterwards with the owner's approval (decisions 212 to 214): deleting a device's history failed for apps with a stored icon or with an app of the other device merged into them; Merge restore lost a type set by hand; and two changes to a Daily in one second could leave the other device on the first.
- `dotnet restore` still cannot reach nuget.org on this PC. Everything above was built from the local package cache with 10.0.15 packs instead of the 10.0.16 the SDK asks for, through command-line options only.

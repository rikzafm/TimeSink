# 07 Dailies in Core and sync (Mac)

Status: resolved
Spec: ../spec.md (Rules, Data)
Blocked by: 01, 05, 06
Needs a Mac to build and test

A port of tickets 01, 05 (the reminder check only) and 06 to `TimeSinkCore`. The shared fixture decides whether it is right.

## Tasks
- `M006_AppDailies.swift`, the store, the query and the reminder check.
- `SyncWriter.swift` and `SyncReader.swift`: the optional table. The writer already uses a fixed 5; use one constant and keep it.
- Settings keys and defaults in `SettingsKeys.swift`.
- Load `shared/fixtures/dailies.json` in the Swift fixture tests.
- Mac queries join time across devices differently from Windows (decision 204). Check the Play 10 minutes rule against the fixture's overlap cases rather than assuming `UsageDays.slices` matches.

## Done when
- Every case in `dailies.json` passes on the Mac.
- A PC snapshot with dailies imports on the Mac, and the other way round, using `CrossPlatformDatabaseTests`.
- The full Swift suite passes on a Mac. If it was only written and not run, say so here and do not mark this resolved.

## Comments

## Answer

Done 2026-12-30 on macOS 27.2, Swift 6.4, uncommitted.

**Built**
- `TimeSinkCore/Dailies`: `DailyStore`, `DailiesQuery`, `GameDays`, `ResetTime`, `ReminderSettings` and `DailyReminders`, a port of `Core/Dailies`. `LocalDays.atTime` places a wall-clock time as `LocalDays.AtTime` does.
- `M006_AppDailies`. `SyncManifest.currentSchemaVersion` (5) is now the one constant for the manifest, `user_version` and the reader. The reader compared with the latest migration before.
- `SyncWriter` and `SyncReader`: the optional `app_dailies` table. Merge restore copies it, newer row wins. Deleting a device's history clears it.

**Checked**

| Done when | Result |
|---|---|
| Every case in `dailies.json` | `DailiesFixtureTests`: 33 of 33 cases and 23 of 23 reminder cases (39 checks), every field, a new `DailyReminders` for each check. It fails on a field it does not know. Breaking five rules on purpose (open at the reset, ended at the reset, overlaps, added at a reset, exactly 600 s) failed the matching case each time. |
| Snapshots both ways | The snapshot in `CrossPlatformDatabaseTests` was written by the Windows `SyncWriter` itself, run on .NET 10 on this Mac from a scratch copy. By hand, two rounds between the C# Core and the Swift Core: a time set on either side arrived on the other, the newer edit won, and no `updated_utc` changed. A real PC was not involved. |
| Full Swift suite | 296 of 296 with tickets 08 and 09, 0 skipped (211 of 211 before any change). |

**Notes**
- `UsageDays.slices` was not used: Play 10 minutes counts with `UsageUptime.openSeconds`, which joins overlaps across devices.
- `UsageWindow` on the Mac does not drop Sessions that start after "now"; the C# source does. `DailiesQuery` passes the bound itself.

**Fixed afterwards, the same on Windows** (approved by the owner)
- `DailyStore.save` stores the later of now and one second after the group's newest row. Two edits in one second both arrive, and an edit beats what this device already had, also when the other clock runs ahead. An edit made without having seen a newer one still loses (`DailyStoreTests`, `DailiesSyncTests`).
- `DeviceHistory.delete` replaces the SQL in `AppState`. A Main app of the device that has Merged apps elsewhere gets an heir first, as in make main, and a newer reset time stored on an app that goes moves to the Main app that stays. Icons and goals are deleted too. An error is logged (`DeviceHistoryTests`).
- Merge restore copies `kind`, `is_background` and `updated_utc` of an app it adds, so a type set by hand and its Daily survive. It copied none of them before.

**About the tests**
- The existing tests read the real Keychain items when they open a file database or an `AppState` without a key. All runs here were behind a sandbox that denied the Keychain, the real data folder and writes to `/Applications`.

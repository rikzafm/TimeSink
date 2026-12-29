# 07 Dailies in Core and sync (Mac)

Status: ready-for-agent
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

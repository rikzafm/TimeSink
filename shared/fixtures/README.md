# Shared Test Fixtures

This directory contains shared cross-platform test fixtures formatted in JSON. Both the Windows (C#) test suite and the macOS (Swift) test suite load these fixtures to verify that both implementations produce identical results for the tracking engine, database accumulation, midnight/DST handling, crash recovery, and backup/restore.

---

## 1. Fixture Files

| File | Purpose |
|---|---|
| `single-session.json` | Process lifecycle, start/stop offsets, and coalescing multiple processes of one app into a single continuous session. |
| `midnight-and-dst.json` | Sessions crossing local midnight (UTC and `America/New_York`), and DST transitions (23h spring-forward and 25h fall-back). |
| `suspend-resume-and-power.json` | Suspend/resume, tick-gap fallback (missed sleep detection), shutdown event, and `pauseOnSleep = false`. |
| `lock-and-unlock.json` | Lock and unlock events with `countWhenLocked` enabled (`true`) and disabled (`false`). |
| `crash-recovery.json` | Crash recovery: fresh heartbeat continuation, stale heartbeat (>120s) close at `last_seen`, PID reuse, and short session removal. |
| `min-session-and-clock.json` | `minSessionSeconds` filtering and usage subtraction, exact threshold retention, and backwards clock protection. |
| `accumulator-rebuild.json` | Deterministic multi-day scenario verifying incremental `daily_usage` equals a full `RebuildAll()`. |
| `backup-and-restore.json` | Backup create/replace round trip, idempotent double-merge, and rejection of newer schema versions. |
| `sync-import.json` | *(To be added in Ticket 08)* Snapshot import idempotency. |
| `device-overlap.json` | Multi-device union uptime with overlap counted once across all query results. |
| `dailies.json` | Gacha dailies: which are left or done, the current Game day, and the last seven Game days; before and after a Daily reset, daylight saving, Sessions across a reset, Merged apps, the other device. Also which reminders are due, and their text. |

---

## 2. File Structure

Each fixture file has the following top-level structure:

```json
{
  "name": "fixture-name",
  "description": "Human-readable summary",
  "timeZoneId": "UTC",
  "baseTimeUtc": "2026-03-10T12:00:00Z",
  "settings": {
    "minSessionSeconds": 15,
    "pauseOnSleep": true,
    "countWhenLocked": true
  },
  "apps": [
    {
      "id": 1,
      "name": "Notepad",
      "path": "c:\\windows\\notepad.exe",
      "bundleId": "com.microsoft.Notepad",
      "addedUtc": 0
    }
  ],
  "cases": [
    {
      "name": "case-name",
      "description": "Scenario description",
      "events": [ ... ],
      "expectedSessions": [ ... ],
      "expectedDailyUsage": { "2026-03-10": 45 }
    }
  ]
}
```

### Event Object Types (`events`)

| Event Type | Fields | Description |
|---|---|---|
| `proc_start` | `pid`, `appId`, `procStartOffset`, `offset` | Process start reported by process monitor. |
| `proc_exit` | `pid`, `offset` | Process exit reported by process monitor. |
| `tick` | `offset` | Engine timer tick at relative second offset from `baseTimeUtc`. |
| `tick_range` | `from`, `to`, `step` | Sequence of ticks from offset `from` to `to` with given `step` seconds. |
| `clock_set` | `offset` | System clock jump to relative second offset. |
| `suspend` | `offset` | Power suspend event at offset. |
| `resume` | `offset` | Power resume event at offset. |
| `lock` | `offset` | Screen lock event at offset. |
| `unlock` | `offset` | Screen unlock event at offset. |
| `shutdown` | `offset` | System shutdown event at offset. |
| `crash_and_restart` | `offset` | Engine termination and restart at offset. |
| `recover_crash` | `offset` | Call to `RecoverFromCrash(now)`. |

---

## 3. How Tests Load Fixtures

### In C# (`TimeSink.Tests`)
Use `FixtureLoader.Load<T>("fixture-name.json")` from `tests/TimeSink.Tests/Tracking/FixtureLoader.cs`. The test loader deserializes the JSON, creates a test rig, plays the event sequence, and asserts that the resulting SQLite sessions and `daily_usage` records match `expectedSessions` and `expectedDailyUsage`.

### In Swift (`TimeSinkCoreTests`)
Use `Bundle.module.url(forResource:withExtension:)` or read from the repository's `shared/fixtures/` path. Decode using `JSONDecoder`, instantiate `TrackingEngine` with protocol fakes, execute the event sequence, and verify the resulting records.

---

## 4. `dailies.json`

This file does not follow the structure in section 2: it replays no events. Each case gives apps, reset times, Sessions and "now", and lists the Dailies expected from them. The rules are in `.scratch/gacha-dailies/spec.md`.

### Top level

`name`, `description`, `timeZoneId` (an IANA id, the default for all cases), `devices` (each with `id`, `name`, `platform`, `isLocal`), `cases` and `reminderCases`.

Every instant is an ISO 8601 string with an explicit offset, such as `2026-12-30T19:42:00Z` or `2026-03-08T03:30:00-04:00`, never a local time without an offset.

### Case input

| Field | Meaning |
|---|---|
| `name`, `description` | What the case is called and what it shows. |
| `timeZoneId` | Optional. Replaces the top-level zone. |
| `now` | The instant the Dailies are read at. |
| `apps` | `id`, `name`, `device` (default: the local device), `kind` (default `Gacha`; stored explicitly, never detected from the name), `mainId` (the Main app a Merged app counts under), `added` (default `2026-01-01T00:00:00Z`), `retired` (`true` for a Retired app). |
| `dailies` | One per stored `app_dailies` row: `app`, `enabled` (default `true`), `resetMinute` (local minutes after midnight, or `null`), `rule` (`open` or `play10`, default `open`), `updatedUtc` (Unix seconds, default 1). |
| `sessions` | `app`, `start`, `end` (`null` while it is still open). |

### Expected output (`expected`)

| Field | Meaning |
|---|---|
| `nextReset` | The soonest reset among the Dailies left, or among all when none are left. `null` without Dailies. |
| `left`, `done` | The Dailies in display order. |

Each entry of `left` and `done` has:

| Field | Meaning |
|---|---|
| `app` | The Main app's id. |
| `name` | The app's name. |
| `playing` | A Session of the group is open now. |
| `playedSeconds` | Seconds inside the current Game day, with overlaps counted once, also across devices. |
| `openedAt`, `device` | The start and device of the earliest Session that touches the current Game day, taken from the local device when it has one, otherwise from the other. Both `null` when there is none. |
| `gameDayStart`, `nextReset` | The bounds of the current Game day. |
| `cells` | Seven strings, oldest first, the current Game day last: `blank` (ended before the app was added), `missed`, `done`, `currentLeft`, `currentDone`. |

A runner must check every field and must run every case in the file, so that a case added later cannot be skipped by accident.

### Example case

Here `pc` is the local device in `devices`. One game was played yesterday but not since its reset at 02:00; the other was opened today.

```json
{
  "name": "one-left-one-done",
  "description": "A Session before the reset counts for the previous Game day only",
  "timeZoneId": "UTC",
  "now": "2026-12-30T19:00:00Z",
  "apps": [
    { "id": 1, "name": "Blue Archive" },
    { "id": 2, "name": "Honkai: Star Rail" }
  ],
  "dailies": [
    { "app": 1, "resetMinute": 120 },
    { "app": 2, "resetMinute": 180 }
  ],
  "sessions": [
    { "app": 1, "start": "2026-12-29T20:00:00Z", "end": "2026-12-29T20:30:00Z" },
    { "app": 2, "start": "2026-12-30T12:00:00Z", "end": "2026-12-30T12:05:00Z" }
  ],
  "expected": {
    "nextReset": "2026-12-31T02:00:00Z",
    "left": [
      {
        "app": 1,
        "name": "Blue Archive",
        "playing": false,
        "playedSeconds": 0,
        "openedAt": null,
        "device": null,
        "gameDayStart": "2026-12-30T02:00:00Z",
        "nextReset": "2026-12-31T02:00:00Z",
        "cells": ["missed", "missed", "missed", "missed", "missed", "done", "currentLeft"]
      }
    ],
    "done": [
      {
        "app": 2,
        "name": "Honkai: Star Rail",
        "playing": false,
        "playedSeconds": 300,
        "openedAt": "2026-12-30T12:00:00Z",
        "device": "pc",
        "gameDayStart": "2026-12-30T03:00:00Z",
        "nextReset": "2026-12-31T03:00:00Z",
        "cells": ["missed", "missed", "missed", "missed", "missed", "missed", "currentDone"]
      }
    ]
  }
}
```

### Reminder cases (`reminderCases`)

Each has `name`, `description`, `apps`, `dailies` and `sessions` as above, plus:

| Field | Meaning |
|---|---|
| `settings` | `enabled` (`dailies.enabled`), `evening` (`dailies.evening`: `Off` or a time), `lastCall` (`dailies.lastCall`, hours, 0 is off), `remindLater` (`dailies.remindLater`). |
| `checks` | The reminder checks to run, in this order, on the same database. |

Each check has:

| Field | Meaning |
|---|---|
| `now` | The instant of the check. A Session that starts later is not there yet: the query itself must leave it out, whatever its session loader does. |
| `notice` | The notification shown: `title` and `body`, or `null`. |
| `status` | The second line of the tray or menu bar tooltip, or `null`. |
| `next` | When the next reminder would come if nothing more were played (the Next reminder tile), or `null`. A game never opened promises none. |

A runner makes a new reminder object for every check, as after a restart, so that only `dailies.sent` in the database remembers what was shown. It passes a clock that writes `HH:mm`, whatever the platform uses.
Two inputs matter only here. A Session of 2026-12-01 in most cases says that the game has been opened before: a game without any Session gets no reminder. And `updatedUtc` of a `dailies` row is compared with the evening time: a Daily set up or changed after it is left out of that evening.

The text limits (63 characters for a title, 255 for a body) and the straight apostrophe are the same on both platforms.

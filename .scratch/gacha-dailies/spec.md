# Gacha dailies: spec

Status: ready-for-agent
Platforms: Windows and Mac
Design: `design/dailies/` (approved 2026-12-30)

## Problem

Gacha games hand out a daily login reward that is lost when the game's day resets. Each game resets at its own time, often in the middle of the user's night, so it is easy to miss one. TimeSink already knows which apps are Gacha and when each was opened, but does nothing with it.

## Solution

For each Gacha app the user enters when it resets. TimeSink then shows on Today which games have not been opened since their last reset, and reminds the user before it is too late. Done is always detected from Sessions; nothing is ticked by hand.

## User stories

1. I set the time a game resets, in my own local time.
2. I see on Today which dailies are left and how long I have.
3. Opening a game marks it done without my doing anything.
4. For a game I often open without playing, I can require 10 minutes instead.
5. I can minimize the Dailies card, and it stays minimized.
6. I get one reminder in the evening if any daily is left.
7. I get a last call before a reset if that game is still not done.
8. If the computer was off or asleep at reminder time, I am reminded when I am back.
9. I can turn dailies on or off on the PC and on the Mac independently.
10. I set a reset time once and both computers use it.
11. Opening a game on one computer counts on the other.
12. Apps that are not Gacha never show any of this.

## Terms (add to `GLOSSARY.md` in ticket 01)

- **Daily**: the login a tracked Gacha app needs once per Game day. _Avoid_: task, quest, checklist item
- **Daily reset**: the local clock time at which a Gacha app starts a new Game day. _Avoid_: server reset, server time
- **Game day**: from one Daily reset of an app to its next. Not a Local day. _Avoid_: server day
- **Done rule**: what makes a Daily done: Open, or Play 10 minutes.
- **Evening reminder**: the notification at a chosen time listing the Dailies left.
- **Last call**: the notification a chosen number of hours before a Daily reset.

## Rules

### Which apps have a Daily

An app group has a Daily when its effective kind is Gacha (`AppGroups`, so Merged apps count as their Main app), it is not retired, its `enabled` is on, and it has a reset time. Changing the type away from Gacha hides the Daily but keeps its stored values, so changing it back restores them.

### Game day

- The current Game day starts at the latest Daily reset at or before now, and ends at the next one.
- Convert local time to an instant with `LocalDays.AtTime`, so daylight saving follows the existing rule (a skipped time moves forward; an ambiguous one takes the later offset). A Game day can last 23 or 25 hours.
- The reset time is stored as local minutes after midnight (0 to 1439). It is not tied to a server or time zone.

### Done

Read Sessions of the whole app group, from **all devices**. The This PC / All devices switch, the Games filter and the day being viewed never change it.

| Rule | Done when |
|---|---|
| Open (default) | the game was open at any moment of the Game day |
| Play 10 minutes | the group's Sessions add up to at least 600 s inside the Game day, overlaps counted once |

- A Session still running from before the reset satisfies Open as soon as the reset passes, because the dailies can still be done in it (owner decision, 2026-12-30). A Session that ended at or before the reset does not. For Play 10 minutes only its time after the reset counts.
- A Daily done by such a Session shows the clock time it was opened, as any other: "Opened 23:10".
- An open Session counts up to now, as in the other queries.
- A Session shorter than `tracking.minSessionSeconds` is deleted when it closes, so a game that crashes at once goes back to not done. This is intended.
- Nothing about done is stored. Current state and history are computed from Sessions with the current reset time and rule, so changing either also changes the history shown.

### Order and numbers

- Dailies left: soonest reset first, then name. Done: name.
- "N left" and "N of M done" count app groups.

## Data

### Migration M006

```sql
CREATE TABLE app_dailies (
  app_id       INTEGER PRIMARY KEY REFERENCES apps(id),
  enabled      INTEGER NOT NULL DEFAULT 1,
  reset_minute INTEGER NULL CHECK (reset_minute BETWEEN 0 AND 1439),
  done_rule    TEXT NOT NULL DEFAULT 'open' CHECK (done_rule IN ('open','play10')),
  updated_utc  INTEGER NOT NULL DEFAULT 0
);
```

M006 also deletes the `sync.imported.*` settings, so a file read before the update is read again with its dailies.

The effective row of a group is the member row with the greatest `updated_utc` (then the Main app's). Writes always go to the Main app and set `updated_utc` to now, or to one second after the newest row of the group if that is later (owner decision, 2026-12-30), so two changes in one second differ and a change always beats what the device already had. This makes merge, unmerge and "make main" work without moving rows.

The UI writes this table; the Agent only reads it. A Replace restore brings the table back with the rest of the database. A Merge restore copies rows for the apps it matches or adds, last write wins, as in sync.

### Settings (per device, never synced)

| Key | Values | Default | Row |
|---|---|---|---|
| `dailies.enabled` | bool | `true` | Track dailies on this PC / Mac |
| `dailies.evening` | `Off`, `20:00`, `21:00`, `22:00`, `23:00` | `21:00` | Evening reminder |
| `dailies.lastCall` | `0`, `1`, `2`, `3` (hours) | `1` | Last call |
| `dailies.remindLater` | bool | `true` | Remind me at sign-in (PC) / on wake (Mac) |
| `dailies.folded` | bool | `false` | internal |
| `dailies.skipped` | app ids | empty | internal: games not offered in the setup card again |
| `dailies.sent` | text | empty | internal: reminders already shown |

`dailies.enabled` defaults to on, but nothing appears until a Gacha app exists.

### Sync

- Reset time, on/off per game and Done rule travel in a new optional table in `snapshot.db`, keyed like `cross_device_merges` because app ids differ between devices:

```sql
CREATE TABLE app_dailies (
  device_id TEXT NOT NULL, exe_path TEXT NOT NULL DEFAULT '', bundle_id TEXT NOT NULL DEFAULT '',
  enabled INTEGER NOT NULL, reset_minute INTEGER NULL, done_rule TEXT NOT NULL, updated_utc INTEGER NOT NULL
);
```

- Last write wins: an incoming row replaces the local one only when its `updated_utc` is greater. The incoming value is kept, not replaced with now, so two devices do not bounce a change back and forth. A row for an unknown app, or with an invalid value, is ignored.
- **The snapshot schema version stays 5.** `SyncReader` rejects a file whose `schemaVersion` is above its own latest migration, and the Windows writer derives that number from the latest migration. Shipping M006 without changing this would make a not-yet-updated Mac refuse every PC file. The table is optional and additive, and old readers ignore it, so the writer must use a fixed snapshot version (`SyncManifest.CurrentSchemaVersion`, 5) that no longer follows migrations. The Mac writer already uses a fixed 5.
- Saving a Daily triggers an immediate export, as classification edits do (decision 202).
- "On the other computer" only works for a game whose PC and Mac apps are merged. Unmerged, they are two apps with a Daily each.

## Screens

Follow the boards. All text goes through the string tables and all colours through theme tokens. Times use the platform's existing clock format; durations use the existing `HoursMinutes` text.

### Today card

- Sits below the stat tiles (below the chart in All devices, where tiles are hidden) and above the untracked-apps card and the app rows.
- Shown when dailies are on for this device, the live day is shown, and at least one Daily exists. Hidden on past days.
- Header: quest marker, "N dailies left ›", "N of M done", and an arrow. The title opens the Dailies screen; the arrow folds or unfolds.
- One row per Daily left: App tile, name, status, time to reset. Status: "Not opened yet · resets 02:00"; "Playing now · 4 of 10 min" in accent while a Play 10 game runs. At most four rows, then "and N more", which opens the Dailies screen.
- Below the rows, a check and the names of the done games. One opened only on the other device gets its short name: "Honkai: Star Rail (Mac)".
- Folded: header only, with "Next reset in 6h 18m" on the right. The soonest reset among the Dailies left.
- Less than 60 minutes before the reset of a Daily left: orange border, and "Resets in 48m" in orange. It stays folded if it was folded.
- All done: one line, green check marker, "All N dailies done", "Next reset 02:00", no arrow.
- The countdown updates every minute without a new query. State refreshes with the view and when a reset passes.

### Setup card

- Takes the card's place in the same position when dailies are on and at least one Gacha group has no stored row and is not in `dailies.skipped`. If other Dailies already exist, it appears below their card.
- One row per such game with an empty time field. "Track dailies" stores the filled ones and adds the blank ones to `dailies.skipped`. It is disabled while every field is blank or any filled one is invalid. "Not now" adds all of them to `dailies.skipped`.
- A skipped game can still be set up in its App settings.

### Dailies screen

- A full overlay with the App detail header: "‹ Today", "Dailies", and "Reminders", which opens Settings at Gacha dailies.
- Tiles: Next reset, Done, Next reminder. Next reset is the soonest among Dailies left, or among all when none are left. Next reminder is the next evening reminder or last call that would fire now, or "Off".
- "TO DO · N" and "DONE · N" lists; an empty list is not shown. Each row: tile, name, status, seven day cells, time to reset. A click opens that game's App settings, and closing it returns here.
- Cells are the last seven Game days with the current one last: done, missed, current not done, current done. Days that ended before the app was added are left blank.
- Escape and back shortcuts follow decision 198.

### App settings

- A DAILIES section after the first card, only while the type is Gacha. Picking another type removes it at once.
- Track dailies: `enabled`. Off dims the two rows below.
- Resets every day at: a field with − and + (one hour, wrapping, minutes kept). It accepts `3:00`, `03:00` and `3:00 am`. Valid text is saved on Enter or when focus leaves and is redrawn in the platform's format. Invalid text is not saved and shows "Type a time like 03:00" in orange; Escape restores the stored time. Below it: "Your time · in 7h 18m", or "Set the time this game resets" when empty.
- Counts as done when: "I open it" or "I play 10 min".

### Settings

- A "Gacha dailies" section after Tracking, with the rows in the table above plus Games, which opens the Dailies screen.
- With dailies off, the other rows are dimmed and inactive.
- The lines that mention the other computer appear only when one is synced. Otherwise: "Shows on Today and in reminders." and "Reset times and what counts as done."

## Reminders

Decided in Core by a pure `Check(now)` over the database, like `AlertEngine`; the Agent and the Mac app only show the result. Runs with the existing 30 s alert check on Windows, and on a timer and on wake on the Mac.

- Nothing is sent when dailies are off, or when nothing is left.
- **Evening:** take the latest evening time at or before now. It is due if it has not been sent, and at least one Daily left was already in its current Game day at that time. So a missed reminder expires by itself as each game resets. It lists only those games.
- **Evening, set up late** (owner decision, 2026-12-30): a game whose Daily was set up or changed after the evening time is not in that evening's reminder. Its last call still comes, and so does the next evening's reminder.
- **Never opened** (owner decision, 2026-12-30): a game without a single Session, on any device and however old, gets no evening reminder and no last call until it has been opened once. The card, the Dailies screen and the tooltip still show it as left.
- **Last call:** due for a Daily left when now is within the chosen hours of its reset, once per game per Game day. Games due in the same check share one notification.
- **Late:** a reminder more than 5 minutes past its time is late. With `dailies.remindLater` off, a late reminder is marked sent without being shown.
- One check shows at most one notification. When both are due, the last call is shown and the evening one is marked sent, unless the evening one lists other games too. Then one evening notification covers all of them, and the last call is marked sent.
- `dailies.sent` survives a restart, and entries for past Game days are dropped.
- Each device reminds on its own. A game done on one stops the other once the sync file has been read.

| Case | Title | Body |
|---|---|---|
| Evening, several | 2 dailies left | Resets: Blue Archive 02:00, Honkai: Star Rail 03:00. |
| Evening, one | 1 daily left | Blue Archive resets at 02:00. |
| Last call, one | Blue Archive resets in 1h 00m | You haven't opened it since the last reset. |
| Last call, one, Play 10 | Blue Archive resets in 1h 00m | You haven't played 10 minutes since the last reset. |
| Last call, several | 2 dailies reset soon | Resets: ... |

- Windows titles hold 63 characters and bodies 255. Shorten the body by whole games ("and 3 more"), never inside a name.
- Clicking the notification opens the flyout or popover on the Dailies screen, also when it is already open. It never closes it.
- The tray and menu bar tooltip gets a second line: "2 dailies left, next reset 02:00". The first line is "TimeSink", as on Windows today (the Mac has no tooltip yet). Without dailies, or when off, there is only the first line.
- The Mac asks for notification permission when the user first sets up a Daily or turns on a reminder, not at launch. If refused, the reminder rows say so and link to System Settings.

## Constraints

- No network access. There is no built-in list of reset times.
- Agent budgets hold: 15 MB and about 0% CPU idle. The check reads only Sessions since the earliest Game day start.
- Core stays free of WPF, Win32 and SwiftUI. The Agent stays AOT-safe.

## Testing

Both platforms must agree, so rules are tested through one shared fixture, `shared/fixtures/dailies.json`, run by `SharedFixtureTests.cs` and the Swift fixture loader. It feeds apps, Sessions, reset times, zone and "now" in, and expects the Dailies with their state, history and due reminders out. Prefer this over tests of internals.

It must cover: before and after a reset; a reset at 00:00; resets in the evening and after midnight; both daylight saving changes; a Session across the reset under both rules (done at once for Open, after 600 s for Play 10 minutes); a Session that ends exactly at the reset; 599 s and 600 s; overlapping Sessions of Merged apps; a Session on the other device; a retired app; a type changed away from Gacha; an app added three days ago; each reminder case, including late, expired, both due at once, and already sent.

## Out of scope

- Ticking a Daily by hand. **Known limit:** dailies done on a phone are not seen, so that game stays "not opened". The user can turn off Track dailies for it.
- Server or region choice, and looking up reset times.
- Weekly resets, events, stamina or energy timers.
- Snooze or buttons on notifications (Windows tray balloons have none).
- Launching the game from TimeSink.
- Different time zones on the two computers. The reset time is local, so it would mean a different moment on each.
- A game that follows daylight saving differently from the user: they change its time by hand.

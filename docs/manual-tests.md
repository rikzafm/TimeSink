# Manual tests

Source: implementation.md section 12.2. Nothing below has been run yet; every box is unticked on purpose. Fill in
Result (Pass/Fail + notes), Date, Build (version or commit) and Tester when you run each item.

## Checklist (section 12.2)

| Done | Test | How | Result | Date |
|---|---|---|---|---|
| [ ] | Two monitors, taskbar on different edges | Tray icon on each monitor/edge: the flyout opens next to the icon, fully on screen, closes on deactivate | | |
| [ ] | Mixed DPI | Monitors at different scaling (e.g. 100% and 150%): flyout size, text and charts are crisp and correctly placed on both | | |
| [ ] | Explorer restart | Restart explorer.exe (Task Manager > Windows Explorer > Restart): the tray icon comes back, tracking continues | | |
| [ ] | Sleep/resume | Sleep with a tracked app running, resume: session closed at suspend and reopened after, no inflated time | | |
| [ ] | Lock/unlock | Lock and unlock: time follows the "count when locked" setting | | |
| [ ] | Kill Agent mid-session | End `TimeSink.Agent.exe` while a tracked app runs, restart it within 2 minutes (continues) and after more than 2 minutes (closed at last seen); no double counting, no negative durations | | |
| [ ] | Store app | Track Calculator (or another Store app): sessions recorded, shown by package | | |
| [ ] | Elevated app | Track an app run as administrator: it is detected and counted | | |
| [ ] | Rapid tray clicking | Click the tray icon fast: no reopen flicker | | |
| [ ] | Install/uninstall on a clean user profile | See "Installer" below | | |
| [ ] | Theme install via double-click | Post-v1 (installable themes are out of v1 scope, decision 8): record N/A or skip | | |

## Installer (clean profile)

Use a fresh Windows user (or VM). Build with `pwsh installer\Build-Package.ps1` on a machine that has Inno Setup 6
(the `.iss` has not been compiled yet).

| Done | Step | Expected | Result | Date |
|---|---|---|---|---|
| [ ] | Run `TimeSink-Setup-<version>.exe` as a standard user | No UAC prompt; installs to `%LocalAppData%\Programs\TimeSink` | | |
| [ ] | Launch, track an app, enable Start with Windows | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\TimeSink` = `"...\TimeSink.Agent.exe" --background` | | |
| [ ] | Install again over the running copy | Agent is stopped and replaced, data kept | | |
| [ ] | Uninstall, answer No to data deletion (mouse starts on No in each of the 3 prompts) | Agent and UI stopped, files removed, Run value gone, `%LocalAppData%\TimeSink` kept | | |
| [ ] | Reinstall and uninstall, answer Yes to all 3 data-deletion prompts | `%LocalAppData%\TimeSink` deleted | | |
| [ ] | Portable zip: unzip to a user folder, run Agent | Works without installer; tray icon and flyout appear | | |

## 24 h soak (budgets, implementation.md section 12)

Budgets: Agent private working set <= 15 MB after 24 h; Agent CPU about 0% (< 0.1% average over 10 min).
Note decision 44/48: the UI About row shows working set, the budget is private bytes.

1. Install (or unzip) the release build on a normal PC and track at least one app that stays open.
2. Start the Agent and note the start time. Use the PC normally for 24 hours, including at least one sleep/resume.
   Do not open the UI more than needed.
3. At start, after 1 h, and after 24 h run in PowerShell:
   ```powershell
   Get-Process TimeSink.Agent | Select-Object StartTime, PrivateMemorySize64, WorkingSet64, CPU, HandleCount
   ```
4. For CPU, sample 10 idle minutes at the end:
   ```powershell
   $p = Get-Process TimeSink.Agent; $c0 = $p.CPU; Start-Sleep 600; $p.Refresh()
   '{0:P3} of one core' -f (($p.CPU - $c0) / 600)
   ```
   (Divide by the logical core count for share of total CPU.)
5. Check `%LocalAppData%\TimeSink\logs\agent.log` for errors and `timesink.db` size.
6. Pass = private bytes <= 15 MB at 24 h, CPU < 0.1% average, no growth trend in handles, no errors, no negative or
   duplicated sessions.

| Sample | Date/time | Private bytes (MB) | Working set (MB) | Handles | CPU s total | Idle CPU % (10 min) |
|---|---|---|---|---|---|---|
| Start | | | | | | |
| +1 h | | | | | | |
| +24 h | | | | | | |

| Field | Value |
|---|---|
| Build / commit | |
| Machine (CPU cores, Windows build) | |
| Tracked apps during soak | |
| Sleep/resume cycles | |
| agent.log errors | |
| DB size at end | |
| Verdict (Pass/Fail) | |
| Date / tester | |

## App detail (All tab)

1. Open the All tab, double-click an app row. The detail page covers the flyout with that app's own icon, name, exe and "tracked since".
2. Check the three tiles against what you know (last opened day/time and length, average session, times opened) and that the year grid colours follow that app only; hover a day for its time and sessions.
3. Use the year arrows (disabled at the first tracked year and the current year), Back, and Esc. Switch the theme to Light and repeat.
4. Double-click an app that is running now: Last opened shows "Running now".

## Two-Machine Integration (Mac + PC sync)

Reference: `.scratch/mac-app/issues/25-two-machine-integration.md` and `shared/sync-format.md`.

| Done | Scenario | Expected | Result | Date |
|---|---|---|---|---|
| [ ] | Both devices active simultaneously | Both export `<deviceId>.tssync`. Overlapping intervals count once in headline union uptime. | | |
| [ ] | One device asleep | Asleep device stops writing; awake device continues tracking and displays previous synced snapshot. | | |
| [ ] | One device offline for a day | Offline device catches up after reconnecting; no duplicate or missing sessions. | | |
| [ ] | Clocks a few minutes apart | Start/end times recorded in UTC; union uptime calculations properly merge without negative durations. | | |
| [ ] | Device renamed in Settings | Snapshot manifest and devices table reflect updated name; other machine updates display name on next sync. | | |
| [ ] | Device forgotten | Remote device marked 'forgotten'; sync pauses for that device while tracked history is retained. | | |
| [ ] | OneDrive conflict copy (`<id>-<hostname>.tssync`) | Conflict copy is ignored; primary `<id>.tssync` continues syncing normally. | | |
| [ ] | Placeholder file (`.com.apple.cloudprovider...`) | Reader detects un-hydrated cloud placeholder and sets state to `pending`. | | |
| [ ] | Third device snapshot | Ignored by 2-device sync engine; Devices screen shows 'Only two devices are supported yet'. | | |
| [ ] | Cross-device app merge (e.g. Chrome + Chrome.exe) | Merging links canonical ID; combined hours displayed under canonical name across both machines. | | |
| [ ] | All-devices figures match | Both apps show identical union uptime and app totals for the same day within one sync interval. | | |
| [ ] | Windows `.timesink` backup restore on Mac | Inspect, Replace (with safety copy), and Merge restore Windows backup onto Mac with matching numbers. | | |

## Mac App Soak & Budgets (24 h)

Reference: `.scratch/mac-app/issues/26-soak-docs-release.md`.
Budgets: Mac app memory <= 30 MB working set; CPU near 0% idle (< 0.1% average over 10 min).

| Sample | Date/time | Memory (MB) | Idle CPU % (10 min) | Notes |
|---|---|---|---|---|
| Start | | | | |
| +1 h | | | | |
| +24 h | | | | |
## Gacha dailies (both platforms)

Reference: `.scratch/gacha-dailies/spec.md`, ticket 10. Use two real games and at least two resets. Write the date in every row.

| Done | Scenario | Expected | PC | Mac | Date |
|---|---|---|---|---|---|
| [ ] | PC updated, Mac still on the old version | Sync keeps working both ways; the Mac ignores the reset times. | | | |
| [ ] | Both updated | A reset time set on one shows on the other after one sync, and the other way round. | | | |
| [ ] | Hover the tray or menu bar icon | "TimeSink", and below it "2 dailies left, next reset 02:00" in your clock format. | | | |
| [ ] | A real reset passes with the flyout or popover open | The game moves back to left (or stays done if it is running) within a second or two, without a click. | | | |
| [ ] | Evening reminder at its time | One notification. Clicking it opens Dailies; with the flyout already open it switches and stays open. | | | |
| [ ] | Last call | Once, for a game not opened since the evening reminder. None for one that was. | | | |
| [ ] | Set up a game after the evening reminder time, and track one that was never opened | The first is quiet that evening and has its last call; the second gets no reminder until it has been opened once. | | | |
| [ ] | A reminder while a game runs full screen | Note what Windows or macOS does with it: shown, or kept in the notification centre. | | | |
| [ ] | PC off at reminder time | One reminder after signing in, listing only games that have not reset since. | | n/a | |
| [ ] | Mac asleep at reminder time | One reminder after waking, not listing a game opened on the PC meanwhile once its file has been read. | n/a | | |
| [ ] | Both computers on at reminder time | Each reminds once. A game opened on one is done on the other after a sync. | | | |
| [ ] | Dailies off on one computer | No card, no reminder and no second tooltip line there; the other is unchanged. | | | |
| [ ] | Sync off | Each computer goes by its own Sessions. The lines that name the other computer are gone from Settings. | | | |
| [ ] | Explorer restarted (PC) | The tooltip's second line is still there. | | n/a | |

## Layouts and header (decisions 219 to 222)

| Done | Check | Expected | PC | Mac | Date |
|---|---|---|---|---|---|
| [ ] | Settings > Today layout | Each option changes the preview at once and nothing else. Back leaves Today as it was; Apply changes it, also after closing and opening the flyout. | | | |
| [ ] | Settings > Header | The same. With One row the title stands in the footer on every tab. | | | |
| [ ] | Every layout, both device settings | No text cut off or overlapping, also with long device names and a 12-hour clock. | | | |
| [ ] | Timeline | The arrow opens and closes the hourly chart and is remembered. Clicking an hour on the slim bar opens its details. | | | |
| [ ] | Running pill | The dot blinks while the flyout is open, and stands still with animation effects (Windows) or Reduce Motion (macOS) set to stop them. | | | |
| [ ] | Dailies card | Counts down every second, also in the last hour (warning colour), and starts again after a reset. | | | |

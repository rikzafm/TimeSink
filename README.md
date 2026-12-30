<div align="center">

# TimeSink

**See how long your apps have really been open.**

TimeSink sits in the Windows tray or the Mac menu bar and records how long the apps you choose are running,
the way Steam does for games. One click shows your day, week, month or year.

![Windows 10 and 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
![macOS 15](https://img.shields.io/badge/macOS-15-000000?logo=apple&logoColor=white)
![No network](https://img.shields.io/badge/network-none-5d8a1f)
![No telemetry](https://img.shields.io/badge/telemetry-none-5d8a1f)

[What it does](#what-it-does) · [Install on Windows](#install-on-windows) · [Install on a Mac](#install-on-a-mac) · [First steps](#first-steps) · [Your data](#your-data) · [How it works](#how-it-works)

<img src="docs/images/overview.png" width="900" alt="Three TimeSink screens side by side: Today with an hourly chart, Week with a bar per day, and the Wrapped summary of the year">

<sub>Real screens from the Windows app, filled with made-up data.</sub>

</div>

## What it does

- **You choose what is tracked.** Nothing is recorded until you add an app, and an app counts from the moment you add it.
- **It counts open time, not focus time.** An app counts while it is running, also in the background or minimised. TimeSink never looks at window titles, documents, keystrokes or websites.
- **It keeps history when you stop.** You can stop tracking an app and restore it later.
- **It handles messy apps.** Merge a launcher with its game, or an old install with a new one, and overlapping time counts once.
- **It works across a PC and a Mac.** Both write to a synced folder you already have, and the time both were on counts once.

### Five views

| Tab | What it shows |
|:--|:--|
| **Today** | Time so far, an hourly chart, and every app with its running time and a 24-hour strip |
| **Week** | One bar per day, the change from last week, and the last 20 weeks |
| **Month** | A calendar heatmap with weekly totals, the daily average and the best day |
| **Year** | **Pace** (hours per month and where the year is heading), **Wrapped** (a summary you can save as an image) and **Matrix** (apps by month) |
| **All** | Every app in one sortable table |

<table>
  <tr>
    <th>Month</th>
    <th>Year, as a matrix</th>
    <th>All time</th>
  </tr>
  <tr>
    <td><img src="docs/images/month.png" width="280" alt="Month tab: a calendar where brighter days had more hours"></td>
    <td><img src="docs/images/year-matrix.png" width="280" alt="Year tab, Matrix: hours per app for each month"></td>
    <td><img src="docs/images/all-time.png" width="280" alt="All tab: every app with its lifetime hours, average run and when it was last opened"></td>
  </tr>
</table>

### App details and gacha dailies

Click an app to see its whole history. For gacha games, enter the time each one resets: TimeSink shows which you have not opened yet, reminds you in the evening, and once more before the reset. Opening the game marks it done, on either computer.

<table>
  <tr>
    <th>One app</th>
    <th>Dailies</th>
  </tr>
  <tr>
    <td><img src="docs/images/app-detail.png" width="280" alt="App detail: total hours, average run, times opened, and a small calendar for each month"></td>
    <td><img src="docs/images/dailies.png" width="280" alt="Dailies: two games still to open, one done, and the last seven days of each"></td>
  </tr>
</table>

### Make it yours

Pick one of four layouts for Today, with a preview of your own data before you apply it. Themes are dark, light or the same as your system, with a lime, blue or pink accent.

<table>
  <tr>
    <th>Classic</th>
    <th>Tidy</th>
    <th>Side by side</th>
    <th>Timeline, one-row header</th>
  </tr>
  <tr>
    <td><img src="docs/images/layout-classic.png" width="205" alt="Today in the Classic layout"></td>
    <td><img src="docs/images/layout-tidy.png" width="205" alt="Today in the Tidy layout"></td>
    <td><img src="docs/images/layout-side-by-side.png" width="205" alt="Today in the Side by side layout"></td>
    <td><img src="docs/images/layout-timeline.png" width="205" alt="Today in the Timeline layout, with the title moved to the bottom"></td>
  </tr>
</table>

<table>
  <tr>
    <th>Light, lime</th>
    <th>Light, pink</th>
    <th>Dark, blue</th>
  </tr>
  <tr>
    <td><img src="docs/images/theme-light-lime.png" width="280" alt="Today in the light theme with the lime accent"></td>
    <td><img src="docs/images/theme-light-pink.png" width="280" alt="Month in the light theme with the pink accent"></td>
    <td><img src="docs/images/theme-dark-blue.png" width="280" alt="Week in the dark theme with the blue accent"></td>
  </tr>
</table>

## Install on Windows

You need 64-bit Windows 11, or Windows 10 22H2. You do not need administrator rights to install or run TimeSink.

### 1. Get the installer

There is no download on the [Releases page](https://github.com/rikzafm/TimeSink/releases) yet, so for now you build the installer yourself. If someone gave you `TimeSink-Setup-1.0.0.exe`, go to [step 2](#2-run-it).

Install the build tools once, in a terminal. Windows asks for administrator rights for some of them, and the C++ tools are a download of several gigabytes.

```powershell
winget install Git.Git
winget install Microsoft.PowerShell
winget install Microsoft.DotNet.SDK.10
winget install JRSoftware.InnoSetup
winget install Microsoft.VisualStudio.2022.BuildTools --override "--wait --passive --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended"
```

Open a **new** terminal, so it finds the new tools, and build:

```powershell
git clone https://github.com/rikzafm/TimeSink.git
cd TimeSink
pwsh installer\Build-Package.ps1
```

The `artifacts` folder now holds two files. Use one of them:

| File | Choose it if |
|:--|:--|
| `TimeSink-Setup-1.0.0.exe` | You want a normal install with a Start menu entry and an uninstaller. **Recommended.** |
| `TimeSink-portable-win-x64.zip` | You do not want to install anything. |

### 2. Run it

**Installer**

1. Run `TimeSink-Setup-1.0.0.exe`. The file is not signed, so Windows may say it "protected your PC". If you built it yourself or trust who gave it to you, choose **More info**, then **Run anyway**.
2. Follow the steps and leave **Start TimeSink now** ticked.
3. Look for the TimeSink icon near the clock. If you do not see it, click the **^** arrow; you can drag the icon out from there.

**Portable**

1. Unzip the file into a folder you will keep.
2. Run `TimeSink.Agent.exe`. Keep the `ui` folder next to it.

TimeSink starts with Windows. To change that, turn off **Settings → General → Open at login**.

### Update

Run the newer installer. It closes TimeSink, replaces it and starts it again, and your history and settings stay. For the portable version, right-click the tray icon, choose **Quit**, and replace the files.

### Uninstall

- **Installer:** open Windows **Settings → Apps → Installed apps → TimeSink → Uninstall**. It asks whether to delete your history too; the answer is no unless you confirm three times.
- **Portable:** turn off **Open at login**, right-click the tray icon, choose **Quit**, and delete the folder. Your history stays in `%LocalAppData%\TimeSink` until you delete that too.

## Install on a Mac

You need macOS 15 and Xcode 16 or later. The Mac app is always built from source, on the Mac that will use it.

```bash
git clone https://github.com/rikzafm/TimeSink.git
cd TimeSink
./mac/build-app.sh --install --open
```

This builds TimeSink, puts it in `/Applications` and opens it. Look for its icon in the menu bar; there is no Dock icon. To start it with your Mac, turn on **Open at login** in Settings.

**To update**, run `git pull` and the last command again. Your history stays.

**To uninstall**, turn off **Open at login**, then run `killall TimeSinkApp` and move TimeSink from Applications to the Trash. Your history stays in `~/Library/Application Support/TimeSink` until you delete it.

<details>
<summary>macOS asks for Keychain access after every update</summary>

The database key is in your Keychain, and macOS remembers which app may read it by the app's signature. Without a certificate, each build looks like a new app, so macOS asks again.

If you have a code-signing certificate, put its SHA-1 on the first line of `mac/.signing-identity` (git ignores this file) and build again. `security find-identity -v -p codesigning` lists your certificates. A build signed this way contains the certificate's name, so do not hand it out.

</details>

## First steps

1. Click the TimeSink icon. The window opens next to it and closes when you click elsewhere.
2. Choose **+ Add app**.
3. Pick an app under **Running** or **Installed**. On Windows you can also use **Browse** to choose an `.exe` or a shortcut.
4. Leave TimeSink alone. The numbers grow while your apps run.

On Windows, new Steam games are added for you. You can turn that off under **Settings → Tracking → Track Steam games**.

<details>
<summary>Keyboard shortcuts on Windows</summary>

| Keys | Action |
|:--|:--|
| <kbd>Ctrl</kbd> + <kbd>1</kbd> to <kbd>5</kbd> | Go to Today, Week, Month, Year or All |
| <kbd>Ctrl</kbd> + <kbd>Tab</kbd> | Next tab (add <kbd>Shift</kbd> for the previous one) |
| <kbd>Alt</kbd> + <kbd>←</kbd> or <kbd>→</kbd> | Earlier or later day, week, month or year |
| <kbd>Ctrl</kbd> + <kbd>N</kbd> | Add an app |
| <kbd>Ctrl</kbd> + <kbd>G</kbd> | Show games only |
| <kbd>Ctrl</kbd> + <kbd>,</kbd> | Settings |
| <kbd>Ctrl</kbd> + <kbd>F</kbd> | Search the settings |
| <kbd>Esc</kbd> | Go back, then close |

</details>

### Use it on more than one computer

1. Install TimeSink on each computer.
2. On each one, open **Settings → Devices and sync** and turn sync on.
3. Choose the same folder on both, inside OneDrive, iCloud Drive, Google Drive, Dropbox or anything else that syncs files.
4. Optional: set the same passphrase on both to encrypt the files in that folder.

Each computer writes one file with its own history and reads the others. Use the two-icon switch at the top of the window to show this computer or all of them.

## Your data

Everything stays on your computer, in an encrypted database. TimeSink has no accounts, no telemetry and no update check, and it never connects to the internet. If you turn on sync, your own cloud app moves the files.

| | Windows | Mac |
|:--|:--|:--|
| Database | `%LocalAppData%\TimeSink\timesink.db` | `~/Library/Application Support/TimeSink/timesink.db` |
| Encryption key | `.dbkey` in the same folder, tied to your Windows account | Your Keychain |
| Backups | `backups` in the same folder, daily by default | `backups` in the same folder |

> [!IMPORTANT]
> **A `.timesink` backup only opens on the computer and user account that made it**, because it is encrypted with that computer's key. On Windows, deleting the `TimeSink` data folder deletes the key too, and backups you copied elsewhere can no longer be opened.
>
> To move your history to another computer, use [sync](#use-it-on-more-than-one-computer) while the old one still works. To keep a copy you can always read, use **Settings → Backup and data → Export data**.

## How it works

On Windows, TimeSink is two programs that share one database. The Agent is always running, so it is small (about 23 MB of memory). The window is a separate program that the Agent starts when you click the icon. On the Mac, one menu bar app does both jobs.

```mermaid
flowchart LR
    Apps["Apps you track"]
    You(["You"])
    subgraph Windows["TimeSink on Windows"]
        Agent["<b>Agent</b><br/>tray icon, always running"]
        DB[("Encrypted<br/>database")]
        UI["<b>Window</b><br/>charts and settings"]
    end
    Folder[/"Synced folder<br/>(optional)"/]
    Mac["TimeSink on a Mac"]

    Apps -- "start and stop times" --> Agent
    Agent -- "writes" --> DB
    DB -- "reads" --> UI
    You -- "click the icon" --> Agent
    Agent -- "opens" --> UI
    Agent <-. "one file per computer" .-> Folder
    Folder <-.-> Mac
```

| Folder | Contents |
|:--|:--|
| `src/TimeSink.Core` | Tracking rules, reports, backup and sync (C#, no UI) |
| `src/TimeSink.Agent` | The tray program (C#, Native AOT) |
| `src/TimeSink.UI` | The window (WPF) |
| `mac/TimeSinkCore` | The Mac app (Swift) |
| `shared` | The sync format, and test cases both platforms must pass |
| `themes` | Colours and texts |
| `installer` | Packaging scripts for Windows |

## Development

```powershell
# Windows
dotnet test
```

```bash
# Mac
cd mac/TimeSinkCore && swift test
```

Read [`implementation.md`](implementation.md) for the specification and [`docs/decisions.md`](docs/decisions.md) for the decisions that override it. [`GLOSSARY.md`](GLOSSARY.md) explains the terms, [`design/`](design) holds the approved designs, and [`docs/manual-tests.md`](docs/manual-tests.md) is the manual test checklist.

## Licence

No licence has been chosen yet.

# Gacha dailies: design boards

A snapshot of the "TimeSink gacha dailies" canvas (https://claude.ai/artifact/7uoJjDZQ9Za9TZ8RukB2Bc, private), approved 2026-12-30. Spec: `.scratch/gacha-dailies/spec.md`.

Each `*.dc.html` is one board and needs the canvas runtime (`support.js`), so view it in the canvas, not by opening the file. `canvas.json` holds positions, titles and order. Numbers and games are sample data. "Now" in every board is Wednesday 30 Dec, 19:42.

| File | Board | Tickets |
|---|---|---|
| `Main.dc.html` | Windows · Today with the Dailies card | 03 |
| `Dailies.dc.html` | Windows · Dailies screen | 04 |
| `GameSetup.dc.html` | Windows · App settings, type Gacha | 02 |
| `GameSetupOther.dc.html` | Windows · App settings, any other type (no Dailies section) | 02 |
| `Settings.dc.html` | Windows · Settings, Gacha dailies section | 05 |
| `CardStates.dc.html` | Card: setup, playing, minimized, last hour, other device, all done | 03, 08 |
| `Reminders.dc.html` | Notifications and tooltips, both platforms | 05, 09 |
| `MacToday.dc.html` | Mac · Today | 08 |
| `MacDailies.dc.html` | Mac · Dailies screen | 08 |
| `MacGameSetup.dc.html` | Mac · App settings | 08 |
| `MacSettings.dc.html` | Mac · Settings | 09 |

## How to read them

- The Windows boards were compared with captures of the running app. The Mac boards come from the SwiftUI source and were not compared with the running Mac app. When a board and the running app disagree about something that already exists, the app wins.
- App tiles show letters. The app draws the real App icon.
- The boards use Segoe UI and the Pulse dark colours. Build with theme tokens, never the hex values.

## Quest marker

The card's logo. 12 x 12 pixels drawn at 24 x 24, so one pixel is 2 units. Snap to device pixels and turn anti-aliasing off. `a` light, `b` base, `c` dark, `.` empty.

    Dailies left      All done
    ....aaaa....      ............
    ...abbbbc...      ..........ab
    ...abbbbc...      .........abb
    ...abbbbc...      ........abbc
    ...abbbbc...      ab.....abbc.
    ....abbc....      abb...abbc..
    ....abbc....      .abb.abbc...
    .....bc.....      ..abbbbc....
    ............      ...abbc.....
    ....abbc....      ....bc......
    ....abbc....      ............
    .....cc.....      ............

| Tone | Dailies left (`warning`) | All done (`accent`) |
|---|---|---|
| light | `#ffdcae` | `#e6ffad` |
| base | `#ffb86b` | `#c6f26b` |
| dark | `#c0732e` | `#75a826` |

Take the base from the theme (`warning`, `accent`) and derive the light tone by mixing in white and the dark tone by mixing in black, so the Blue and Pink accents and the light theme work.

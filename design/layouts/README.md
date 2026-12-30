# Today layouts and headers: design boards

A snapshot of the "TimeSink Today – compact header" canvas (https://claude.ai/artifact/1pUP8XHZXGbkLCrC6EkkuQ, private), 2026-12-30. Decisions 219 to 222.

Each `*.dc.html` is one board and needs the canvas runtime (`support.js`), so view it in the canvas, not by opening the file. Every board starts in All devices; its device switch shows This PC. Numbers and apps are sample data.

| File | Layout | Header on the board | Top of the Dailies card, This PC / All devices |
|---|---|---|---|
| `MainAll.dc.html` | Classic | Two rows | 375 / 332 px |
| `TidyAll.dc.html` | Tidy | Two rows | 269 / 269 px |
| `SideBySideAll.dc.html` | Side by side | Two rows | 218 / 218 px |
| `TimelineAll.dc.html` | Timeline | One row | 153 / 156 px |

In the app the layout and the header are separate settings, so any layout goes with either header. Build with theme tokens, never the hex values.

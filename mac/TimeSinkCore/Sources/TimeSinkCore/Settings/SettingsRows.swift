import Foundation

/// The sections of the Settings page, in page order.
public enum SettingsSectionID: String, CaseIterable, Sendable {
    case general = "GENERAL"
    case tracking = "TRACKING"
    case dailies = "GACHA DAILIES"
    case appearance = "APPEARANCE"
    case devices = "DEVICES AND SYNC"
    case backup = "BACKUP AND DATA"
    case about = "ABOUT"

    public var title: String { rawValue }
}

/// The rows of the Settings page, in page order.
public enum SettingsRowID: CaseIterable, Sendable {
    case openAtLogin, weekStart, keyboardShortcuts
    case pauseWhileSleep, countWhenLocked, minSession
    case dailiesEnabled, eveningReminder, lastCall, remindOnWake, dailiesGames
    case theme, accent, menuBarTime, todayLayout, header, appIcon
    case sync, deviceName, shortDeviceNames
    case automaticBackup, backUpNow, restore, export, deleteHistory
    case about
}

/// What a row of the Settings page says, and what else finds it in the search box. The page takes its texts from here.
public struct SettingsRow: Sendable, Equatable {
    public let id: SettingsRowID
    public let section: SettingsSectionID
    public let label: String
    public var desc = ""
    /// The choices the row offers, as they are written on the page.
    public var options: [String] = []
    /// Words people look for that the page does not show.
    public var keywords = ""

    /// Every row in page order. The switch has no default, so a new row cannot be left out.
    /// - Parameter otherDevice: Whether another device is synced: two dailies rows then mention it.
    public static func all(otherDevice: Bool) -> [SettingsRow] {
        SettingsRowID.allCases.map { of($0, otherDevice: otherDevice) }
    }

    public static func of(_ id: SettingsRowID, otherDevice: Bool) -> SettingsRow {
        func row(_ section: SettingsSectionID, _ label: String, _ desc: String = "", _ options: [String] = [], _ keywords: String) -> SettingsRow {
            SettingsRow(id: id, section: section, label: label, desc: desc, options: options, keywords: keywords)
        }
        switch id {
        case .openAtLogin:
            return row(.general, "Open at login", "Starts quietly in the menu bar", "startup autostart launch boot sign in")
        case .weekStart:
            return row(.general, "Week starts on", "", ["Mon", "Sun", "Sat"], "monday sunday saturday first day calendar")
        case .keyboardShortcuts:
            return row(.general, "Keyboard shortcuts", "View navigation keys, shortcuts, and ESC hierarchy", "hotkeys escape guide help")

        case .pauseWhileSleep:
            return row(.tracking, "Pause while the Mac sleeps", "", "asleep standby lid wake stop")
        case .countWhenLocked:
            return row(.tracking, "Keep counting when locked", "", "lock screen away")
        case .minSession:
            return row(.tracking, "Ignore short runs", "Shorter than this are dropped", ["5s", "15s", "30s"], "minimum seconds session")

        case .dailiesEnabled:
            return row(.dailies, "Track dailies on this Mac", otherDevice ? "Your PC has its own switch." : "Shows on Today and in reminders.", "notification alert quest login")
        case .eveningReminder:
            return row(.dailies, "Evening reminder", "One notification if any are still left.", ReminderSettings.evenings.map { eveningText(ResetTime.parse($0)) }, "alert time")
        case .lastCall:
            return row(.dailies, "Last call", "Again before a reset", ReminderSettings.lastCalls.map(lastCallText), "notification alert reminder hours")
        case .remindOnWake:
            return row(.dailies, "Remind me on wake", "When the Mac was asleep at reminder time.", "notification alert missed late")
        case .dailiesGames:
            return row(.dailies, "Games", otherDevice ? "Reset times, shared with your PC." : "Reset times and what counts as done.", "reset time play 10 minutes open done rule")

        case .theme:
            return row(.appearance, "Theme", "Follows macOS when set to System", ["System", "Dark", "Light"], "dark light mode colour color")
        case .accent:
            return row(.appearance, "Accent", "", ["Lime", "Blue", "Pink"], "colour color")
        case .menuBarTime:
            return row(.appearance, "Show time in the menu bar", "Today’s total next to the icon", "clock hours")
        case .todayLayout:
            return row(.appearance, "Today layout", "How much room the top of Today takes.", TodayLayout.allCases.map(\.label), "view design chart compact arrangement preview")
        case .header:
            return row(.appearance, "Header", "The title above the tabs, or one row.", HeaderStyle.allCases.map(\.label), "top bar tabs logo title compact preview")
        case .appIcon:
            return row(.appearance, "App icon", "How TimeSink looks in the menu bar.", "logo symbol dock")

        // The page describes these two by their state, which would make a row come and go while it is searched for.
        case .sync:
            return row(.devices, "Sync with other devices", "", "pc windows computer cloud onedrive icloud dropbox folder encryption password passphrase merge forget")
        case .deviceName:
            return row(.devices, "This Mac is called", "Shown on combined reports", "device name rename computer")
        case .shortDeviceNames:
            return row(.devices, "Use short device names", "Show short labels (PC / Mac) on views instead of full device names", "computer")

        case .automaticBackup:
            return row(.backup, "Automatic backup", "Keeps the last 7 plus one per month", ["Off", "Daily", "Weekly"], "schedule save copy")
        case .backUpNow:
            return row(.backup, "Back up now", "", "last backup save copy run")
        case .restore:
            return row(.backup, "Restore from backup", "Replace or merge data from a .timesink file", "import recover load")
        case .export:
            return row(.backup, "Export data", "Export every run and daily totals as CSV or JSON", "download sessions")
        case .deleteHistory:
            return row(.backup, "Delete all history", "Apps and settings are kept", "clear erase reset wipe remove")

        case .about:
            return row(.about, "TimeSink for Mac", "Native Apple Silicon · Version 1.0.0", "version")
        }

        func row(_ section: SettingsSectionID, _ label: String, _ desc: String, _ keywords: String) -> SettingsRow {
            row(section, label, desc, [], keywords)
        }
    }

    public static func eveningText(_ minute: Int?) -> String { minute.map(ResetTime.format) ?? "Off" }
    public static func lastCallText(_ hours: Int) -> String { hours == 0 ? "Off" : "\(hours)h" }
}

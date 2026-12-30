using TimeSink.Core.Data;
using TimeSink.Core.Theming;

namespace TimeSink.Core.Settings;

/// <summary><see cref="Icon"/> and <see cref="Look"/> rows open a page that previews a choice before it is applied.</summary>
public enum SettingKind { Switch, Segmented, Button, Info, Icon, Look }

public sealed record SettingOption(string Value, string Label);

/// <summary>
/// One row of the Settings page. <see cref="Setting"/> is the stored setting behind a Switch/Segmented/Icon/Look row
/// (null for Button/Info rows, which carry no stored value); the row shows its key and default. <see cref="Keywords"/> are
/// words people may search for that the row does not say (<see cref="SettingsSearch"/>); they are never shown.
/// </summary>
public sealed record SettingRow(
    string Id, string Section, string Label, string Description, SettingKind Kind,
    ISetting? Setting = null, IReadOnlyList<SettingOption>? Options = null, bool Danger = false, string Keywords = "")
{
    public string? Key => Setting?.Key;
    public string Default => Setting?.DefaultText ?? "";
    public IReadOnlyList<SettingOption> OptionList => Options ?? [];
}

/// <summary>The single declarative source for the Settings page (implementation.md section 8.3, key table 5.1).</summary>
public static class SettingsCatalogue
{
    public const string General = "General", Tracking = "Tracking", Dailies = "Gacha dailies", Appearance = "Appearance",
        DevicesAndSync = "Devices and sync", Notifications = "Notifications", BackupAndData = "Backup and data", About = "About";

    public static readonly IReadOnlyList<string> Sections = [General, Tracking, Dailies, Appearance, DevicesAndSync, Notifications, BackupAndData, About];

    /// <summary>One option per value the setting accepts, labelled by the value itself unless <paramref name="label"/> says otherwise.</summary>
    private static SettingOption[] Options(ISetting setting, Func<string, string>? label = null)
        => setting.Allowed!.Select(v => new SettingOption(v, label?.Invoke(v) ?? v)).ToArray();

    public static readonly IReadOnlyList<SettingRow> Rows =
    [
        new("startup", General, "Open at login", "Starts quietly in the menu bar", SettingKind.Switch, Setting.Startup, Keywords: "autostart startup boot launch sign in"),
        new("weekStart", General, "Week starts on", "Used by the Week tab and weekly totals.", SettingKind.Segmented, Setting.WeekStartsOn, Options(Setting.WeekStartsOn), Keywords: "monday sunday saturday first day calendar"),
        new("keyboardShortcuts", General, "Keyboard shortcuts", "View navigation keys, shortcuts, and ESC hierarchy.", SettingKind.Button, Keywords: "hotkeys escape"),

        new("pauseOnSleep", Tracking, "Pause while the PC sleeps", "Time stops counting while the computer is asleep.", SettingKind.Switch, Setting.PauseOnSleep, Keywords: "suspend stop idle"),
        new("countWhenLocked", Tracking, "Keep counting when locked", "Apps still running behind the lock screen keep adding up.", SettingKind.Switch, Setting.CountWhenLocked, Keywords: "lock screen"),
        new("minSession", Tracking, "Ignore short runs", "Shorter than this are dropped", SettingKind.Segmented, Setting.MinSessionSeconds, Options(Setting.MinSessionSeconds, v => v + "s"), Keywords: "minimum seconds session"),
        new("suggestApps", Tracking, "Suggest apps I use", "Offer running apps you have not added yet.", SettingKind.Switch, Setting.SuggestApps, Keywords: "untracked recommend"),

        new("steamAutoTrack", Tracking, "Track Steam games", "Add newly installed Steam games automatically.", SettingKind.Switch, Setting.SteamAutoTrack, Keywords: "automatic library"),

        // the first and last of these say more when another device is synced (SettingsView)
        new("dailiesEnabled", Dailies, "Track dailies on this PC", "Shows on Today and in reminders.", SettingKind.Switch, Setting.DailiesEnabled, Keywords: "games login"),
        new("dailiesEvening", Dailies, "Evening reminder", "One notification if any are still left.", SettingKind.Segmented, Setting.DailiesEvening, Options(Setting.DailiesEvening), Keywords: "notification alert time"),
        new("dailiesLastCall", Dailies, "Last call", "Again before a reset, if that game isn\u2019t done.", SettingKind.Segmented, Setting.DailiesLastCall, Options(Setting.DailiesLastCall, v => v == "0" ? "Off" : v + "h before"), Keywords: "notification alert reminder hours"),
        new("dailiesRemindLater", Dailies, "Remind me at sign-in", "When the PC was off at reminder time.", SettingKind.Switch, Setting.DailiesRemindLater, Keywords: "notification missed late reminder startup"),
        new("dailiesGames", Dailies, "Games", "Reset times and what counts as done.", SettingKind.Button, Keywords: "reset time play 10 minutes open done rule"),

        new("theme", Appearance, "Theme", "Follows Windows when set to System", SettingKind.Segmented, Setting.Theme, Options(Setting.Theme), Keywords: "dark light mode colour color"),
        new("accent", Appearance, "Accent", "The highlight colour used across the app.", SettingKind.Segmented, Setting.Accent, Options(Setting.Accent), Keywords: "colour color"),
        new("compact", Appearance, "Compact lists", "Tighter rows in app lists.", SettingKind.Switch, Setting.Compact, Keywords: "density dense small"),
        new("todayLayout", Appearance, "Today layout", "How much room the top of Today takes.", SettingKind.Look, Setting.TodayLayout, Options(Setting.TodayLayout, v => v == nameof(TodayLayout.SideBySide) ? "Side by side" : v), Keywords: "view design chart compact arrangement preview"),
        new("header", Appearance, "Header", "The title above the tabs, or one row.", SettingKind.Look, Setting.Header, Options(Setting.Header, v => v == nameof(HeaderStyle.OneRow) ? "One row" : "Two rows"), Keywords: "top bar tabs logo title compact preview"),
        new("appIcon", Appearance, "App icon", "How TimeSink looks in the tray.", SettingKind.Icon, Setting.AppIcon, Keywords: "logo symbol"),

        new("devicesSync", DevicesAndSync, "Sync with other devices", "Works with OneDrive, Google Drive or any synced folder.", SettingKind.Button, Keywords: "mac computer cloud onedrive icloud dropbox encryption password passphrase merge forget"),
        new("deviceName", DevicesAndSync, "This PC is called", "Shown on combined reports", SettingKind.Info, Keywords: "rename computer"),
        new("shortDeviceNames", DevicesAndSync, "Use short device names", "Show short labels (PC / Mac) on views instead of full device names", SettingKind.Switch, Setting.ShortDeviceNames),
        new("wrappedGroupByPlatform", DevicesAndSync, "Group devices by platform in Wrapped", "Group all Windows devices as PC and macOS as Mac in Year Wrapped cards", SettingKind.Switch, Setting.WrappedGroupByPlatform, Keywords: "mac"),

        new("goalAlerts", Notifications, "Goal and limit alerts", "A notification when a goal or limit is reached.", SettingKind.Switch, Setting.GoalAlerts),
        new("weeklySummary", Notifications, "Weekly summary", "A short recap at the start of each week.", SettingKind.Switch, Setting.WeeklySummary, Keywords: "notification report"),

        new("backupMode", BackupAndData, "Automatic backup", "Keeps the last 7 plus one per month", SettingKind.Segmented, Setting.BackupMode, Options(Setting.BackupMode), Keywords: "schedule"),
        new("backupNow", BackupAndData, "Back up now", "", SettingKind.Button, Keywords: "save copy"),
        new("restore", BackupAndData, "Restore from backup", "Replace or merge data from a .timesink file", SettingKind.Button, Keywords: "import recover load"),
        new("export", BackupAndData, "Export data", "Export every run and daily totals as CSV or JSON", SettingKind.Button, Keywords: "download sessions"),
        new("deleteHistory", BackupAndData, "Delete all history", "Apps and settings are kept", SettingKind.Button, Danger: true, Keywords: "clear erase reset wipe remove"),

        new("resourceUse", About, "Resource use", "What the tracking Agent costs right now.", SettingKind.Info, Keywords: "memory ram cpu performance"),
        new("trackingSince", About, "Tracking since", "", SettingKind.Info),
        new("installFolder", About, "Installed location", "Open the folder TimeSink runs from.", SettingKind.Button, Keywords: "path directory"),
        new("uninstall", About, "Uninstall TimeSink", "Removes the app. You choose whether to keep your history.", SettingKind.Button, Danger: true, Keywords: "delete"),
    ];

    public static SettingRow Find(string id) => Rows.Single(r => r.Id == id);

    public static IEnumerable<SettingRow> InSection(string section) => Rows.Where(r => r.Section == section);

    /// <summary>A stored value if it is valid for the row, else the row's default.</summary>
    public static string Resolve(SettingRow row, string? stored)
        => row.Setting is { } setting && row.Kind is SettingKind.Switch or SettingKind.Segmented or SettingKind.Icon or SettingKind.Look
            ? setting.Resolve(stored)
            : row.Default;

    public static string Read(string dbPath, SettingRow row)
        => Resolve(row, row.Key is null ? null : new FileSettingsSource(dbPath).Get(row.Key));

    public static void Write(string dbPath, SettingRow row, string value)
    {
        if (row.Key is null) return;
        new FileSettingsSource(dbPath).Set(row.Key, Resolve(row, value));
    }
}

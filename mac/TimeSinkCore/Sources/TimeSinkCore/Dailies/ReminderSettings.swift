import Foundation

/// The reminder settings, read together. An evening of nil is Off, and so is a last call of 0 hours. A missing or invalid
/// stored value reads as the default. They belong to this Mac and are never synced.
public struct ReminderSettings: Sendable, Equatable {
    /// The stored evening values, in the order the Settings page offers them.
    public static let evenings = ["20:00", "21:00", "22:00", "23:00", "Off"]
    public static let lastCalls = [0, 1, 2, 3]

    public var enabled = true
    /// Local minutes after midnight.
    public var eveningMinute: Int? = 21 * 60
    public var lastCallHours = 1
    public var remindLater = true

    /// Whether any reminder can come at all with these settings.
    public var anyOn: Bool { enabled && (eveningMinute != nil || lastCallHours > 0) }

    public init(enabled: Bool = true, eveningMinute: Int? = 21 * 60, lastCallHours: Int = 1, remindLater: Bool = true) {
        self.enabled = enabled
        self.eveningMinute = eveningMinute
        self.lastCallHours = lastCallHours
        self.remindLater = remindLater
    }

    public init(db: SQLiteDatabase) {
        enabled = DailySettings.bool(db, SettingKeys.dailiesEnabled, default: true)
        if let e = DailySettings.text(db, SettingKeys.dailiesEvening), Self.evenings.contains(e) { eveningMinute = ResetTime.parse(e) }
        if let h = DailySettings.text(db, SettingKeys.dailiesLastCall).flatMap({ Int($0) }), Self.lastCalls.contains(h) { lastCallHours = h }
        remindLater = DailySettings.bool(db, SettingKeys.dailiesRemindLater, default: true)
    }

    /// How an evening time is stored: "21:00" or "Off".
    public static func stored(eveningMinute: Int?) -> String {
        eveningMinute.map { String(format: "%02d:%02d", $0 / 60, $0 % 60) } ?? "Off"
    }
}

/// Reads and writes the `dailies.*` rows of the settings table.
public enum DailySettings {
    public static func text(_ db: SQLiteDatabase, _ key: String) -> String? {
        guard let stmt = try? db.prepare("SELECT value FROM settings WHERE key = ?1;") else { return nil }
        try? stmt.bind(text: key, at: 1)
        return (try? stmt.step()) == true ? stmt.columnText(at: 0) : nil
    }

    public static func set(_ db: SQLiteDatabase, _ key: String, _ value: String) {
        guard let stmt = try? db.prepare("INSERT INTO settings (key, value) VALUES (?1, ?2) ON CONFLICT(key) DO UPDATE SET value = excluded.value;") else { return }
        try? stmt.bind(text: key, at: 1)
        try? stmt.bind(text: value, at: 2)
        _ = try? stmt.step()
    }

    public static func bool(_ db: SQLiteDatabase, _ key: String, default fallback: Bool) -> Bool {
        switch text(db, key) {
        case "true": return true
        case "false": return false
        default: return fallback
        }
    }

    /// App ids joined by commas. Empty when never stored, or when any part is not a whole number.
    public static func skipped(_ db: SQLiteDatabase) -> Set<Int64> {
        let parts = (text(db, SettingKeys.dailiesSkipped) ?? "").split(separator: ",", omittingEmptySubsequences: false)
        let ids = parts.compactMap { Int64($0) }
        return ids.count == parts.count ? Set(ids) : []
    }

    public static func setSkipped(_ db: SQLiteDatabase, _ ids: Set<Int64>) {
        set(db, SettingKeys.dailiesSkipped, ids.sorted().map(String.init).joined(separator: ","))
    }
}

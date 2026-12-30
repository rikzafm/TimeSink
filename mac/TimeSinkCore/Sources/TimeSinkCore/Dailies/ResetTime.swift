import Foundation

/// A Daily reset as the user types and reads it, and how long until it comes round. The value is local minutes after midnight (0 to 1439).
public enum ResetTime {
    /// Accepts `3:00`, `03:00`, `15:30` and `3:00 am`; nil for anything else. A time that `format` wrote always reads back.
    public static func parse(_ text: String) -> Int? {
        var t = text.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        var half: Int? = nil
        if t.hasSuffix("am") { half = 0 } else if t.hasSuffix("pm") { half = 12 }
        if half != nil { t = String(t.dropLast(2)).trimmingCharacters(in: .whitespaces) }

        let parts = t.split(separator: ":", omittingEmptySubsequences: false)
        guard parts.count == 2, (1...2).contains(parts[0].count), parts[1].count == 2,
              parts.allSatisfy({ $0.utf8.allSatisfy { (48...57).contains($0) } }),
              var h = Int(parts[0]), let m = Int(parts[1]), m <= 59 else { return nil }
        if let half {
            guard (1...12).contains(h) else { return nil }
            h = h % 12 + half
        }
        return h <= 23 ? h * 60 + m : nil
    }

    /// The time as the Mac app writes every clock time: "3:00 am".
    public static func format(_ minute: Int) -> String {
        let h = minute / 60
        return "\(h % 12 == 0 ? 12 : h % 12):\(String(format: "%02d", minute % 60)) \(h < 12 ? "am" : "pm")"
    }

    /// The time `hours` later (or earlier), round the clock: one hour before 00:30 is 23:30.
    public static func shift(_ minute: Int, hours: Int) -> Int {
        ((minute + hours * 60) % 1440 + 1440) % 1440
    }

    /// UTC seconds of the first reset after `nowUtc`.
    public static func next(_ minute: Int, nowUtc: Int64, zone: TimeZone) -> Int64 {
        GameDays.last(1, nowUtc: nowUtc, resetMinute: minute, zone: zone)[0].end
    }

    /// Time left as "6h 18m", rounded up to whole minutes, so it agrees with the clock on the wall: at 19:42:14 a reset at 02:00 is 6h 18m away.
    public static func countdown(_ seconds: Int64) -> String {
        let minutes = (max(0, seconds) + 59) / 60
        return minutes >= 60 ? "\(minutes / 60)h \(String(format: "%02d", minutes % 60))m" : "\(minutes)m"
    }

    /// Time left to the second, "06:18:05": what the Dailies card counts down.
    public static func timer(_ seconds: Int64) -> String {
        let s = max(0, seconds)
        return String(format: "%02d:%02d:%02d", s / 3600, s / 60 % 60, s % 60)
    }
}

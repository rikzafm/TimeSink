import Foundation

/// Local calendar day helpers shared by usage accumulation and queries (DST-aware).
public enum LocalDays {
    public static func dateComponents(for utcSeconds: Int64, timeZone: TimeZone) -> DateComponents {
        var calendar = Calendar(identifier: .gregorian)
        calendar.timeZone = timeZone
        let date = Date(timeIntervalSince1970: TimeInterval(utcSeconds))
        return calendar.dateComponents([.year, .month, .day], from: date)
    }

    public static func dayString(for utcSeconds: Int64, timeZone: TimeZone) -> String {
        let comps = dateComponents(for: utcSeconds, timeZone: timeZone)
        return String(format: "%04d-%02d-%02d", comps.year ?? 1970, comps.month ?? 1, comps.day ?? 1)
    }

    /// The local calendar date as days since 1970-01-01, for stepping from one date to the next.
    public static func dayNumber(of utcSeconds: Int64, timeZone: TimeZone) -> Int64 {
        let local = utcSeconds + offset(at: utcSeconds, timeZone)
        return Int64((Double(local) / 86400).rounded(.down))
    }

    /// UTC unix seconds of a local wall-clock time on a date (a skipped time moves forward by whole hours to the first valid
    /// one; a time that happens twice is its first pass). The same rule as `LocalDays.AtTime` on Windows.
    public static func atTime(dayNumber: Int64, minute: Int, timeZone: TimeZone) -> Int64 {
        var local = dayNumber * 86400 + Int64(minute) * 60
        while true {
            // The offsets in force around that time: two when the clocks change nearby. The first pass has the larger one.
            let offsets = [offset(at: local - 86400, timeZone), offset(at: local + 86400, timeZone)].sorted(by: >)
            for o in offsets where offset(at: local - o, timeZone) == o { return local - o }
            local += 3600
        }
    }

    private static func offset(at utcSeconds: Int64, _ timeZone: TimeZone) -> Int64 {
        Int64(timeZone.secondsFromGMT(for: Date(timeIntervalSince1970: TimeInterval(utcSeconds))))
    }

    /// UTC unix seconds of local midnight for the given date components.
    public static func startOf(year: Int, month: Int, day: Int, timeZone: TimeZone) -> Int64 {
        var calendar = Calendar(identifier: .gregorian)
        calendar.timeZone = timeZone
        var comps = DateComponents()
        comps.year = year
        comps.month = month
        comps.day = day
        comps.hour = 0
        comps.minute = 0
        comps.second = 0
        if let d = calendar.date(from: comps) {
            let start = calendar.startOfDay(for: d)
            return Int64(start.timeIntervalSince1970)
        }
        return 0
    }

    /// UTC unix seconds of local midnight for the start of the next calendar day.
    public static func startOfNextDay(for utcSeconds: Int64, timeZone: TimeZone) -> Int64 {
        var calendar = Calendar(identifier: .gregorian)
        calendar.timeZone = timeZone
        let date = Date(timeIntervalSince1970: TimeInterval(utcSeconds))
        let startOfCurrent = calendar.startOfDay(for: date)
        if let nextDay = calendar.date(byAdding: .day, value: 1, to: startOfCurrent) {
            let startOfNext = calendar.startOfDay(for: nextDay)
            return Int64(startOfNext.timeIntervalSince1970)
        }
        return utcSeconds + 86400
    }
}


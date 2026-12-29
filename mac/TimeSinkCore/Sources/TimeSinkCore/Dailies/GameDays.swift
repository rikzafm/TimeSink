import Foundation

/// One Game day of an app: from the Daily reset at `start` up to, not including, the next one at `end`.
struct GameDay: Sendable, Equatable {
    let start: Int64
    let end: Int64
}

/// Finds an app's Game days. The reset is a wall-clock time placed by `LocalDays.atTime`, so a Game day may last 23 or 25 hours.
enum GameDays {
    /// The `count` Game days up to the current one, oldest first. The current one starts at the latest reset at or before now.
    static func last(_ count: Int, nowUtc: Int64, resetMinute: Int, zone: TimeZone) -> [GameDay] {
        var date = LocalDays.dayNumber(of: nowUtc, timeZone: zone) + 1
        var end = LocalDays.atTime(dayNumber: date, minute: resetMinute, timeZone: zone)
        var days: [GameDay] = []
        while days.count < count {
            date -= 1
            let start = LocalDays.atTime(dayNumber: date, minute: resetMinute, timeZone: zone)
            // Two dates give the same instant when the zone skipped a whole date: that is no Game day.
            if start <= nowUtc && start < end { days.append(GameDay(start: start, end: end)) }
            end = start
        }
        return days.reversed()
    }
}

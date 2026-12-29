import Foundation

/// Which Dailies are left and which are done, worked out from the Sessions every time: nothing about done is stored, so a new
/// reset time or Done rule also changes the history. Sessions of the whole group count, from every Device; the Device scope,
/// the Games filter and the day a view shows change nothing here.
public enum DailiesQuery {
    /// The Game days in a Daily's `cells`, the current one included.
    public static let historyDays = 7

    /// - Parameters:
    ///   - running: The apps known to run, or nil when an open Session counts up to now.
    ///   - days: How many Game days to read: 1 reads no Session older than the earliest current Game day, for a caller that shows no history.
    public static func run(
        db: SQLiteDatabase,
        now: Date,
        zone: TimeZone,
        running: Set<Int64>? = nil,
        days: Int = historyDays
    ) throws -> DailiesResult {
        let nowUtc = Int64(now.timeIntervalSince1970.rounded(.down))
        let apps = try DailyStore.groups(db: db)
        let tracked = try DailyStore.load(db: db, apps: apps).compactMap { group, setup -> Tracked? in
            guard setup.enabled, let minute = setup.resetMinute, UsageRank.kindOf(apps: apps, group: group) == .gacha else { return nil }
            return Tracked(group: group, rule: setup.rule, minute: minute,
                           days: GameDays.last(days, nowUtc: nowUtc, resetMinute: minute, zone: zone))
        }
        guard let from = tracked.map({ $0.days[0].start }).min() else { return DailiesResult() }

        let window = UsageWindow(db: db, context: UsageContext(now: now, zone: zone, running: running, db: db, deviceScope: .all))
        let segments = Dictionary(grouping: window.segments(from: from, to: nowUtc + 1), by: \.group)
        let localDevice = window.localDeviceId ?? ""
        let dailies = tracked.map { build($0, apps: apps, segments: segments[$0.group] ?? [], localDevice: localDevice) }
        return DailiesResult(
            left: sortedByReset(dailies.filter { !$0.done }),
            done: dailies.filter(\.done).sorted { byName($0.name, $1.name) ?? ($0.appId < $1.appId) }
        )
    }

    /// Soonest reset first, then name.
    static func sortedByReset(_ dailies: [Daily]) -> [Daily] {
        dailies.sorted {
            $0.nextResetUtc != $1.nextResetUtc ? $0.nextResetUtc < $1.nextResetUtc : byName($0.name, $1.name) ?? ($0.appId < $1.appId)
        }
    }

    /// Whether `a` comes before `b` in the app's name order; nil when they are equal in it.
    static func byName(_ a: String, _ b: String) -> Bool? {
        switch a.localizedCaseInsensitiveCompare(b) {
        case .orderedAscending: return true
        case .orderedDescending: return false
        case .orderedSame: return nil
        }
    }

    private struct Tracked {
        let group: Int64
        let rule: DoneRule
        let minute: Int
        let days: [GameDay]
    }

    private static func build(_ t: Tracked, apps: AppGroups, segments: [UsageSeg], localDevice: String) -> Daily {
        // openSeconds joins overlapping Sessions whatever their Device, so time open on both at once counts once.
        func played(_ day: GameDay) -> Int64 { UsageUptime.openSeconds(segs: segments, from: day.start, to: day.end) }
        func isDone(_ day: GameDay) -> Bool {
            t.rule == .play10 ? played(day) >= DoneRule.playSeconds : segments.contains { touches($0, day) }
        }

        let today = t.days[t.days.count - 1]
        let done = isDone(today)
        let added = apps.members(group: t.group).map(\.addedUtc).min() ?? 0
        var cells: [DailyCell] = t.days.dropLast().map { $0.end <= added ? .blank : isDone($0) ? .done : .missed }
        cells.append(done ? .currentDone : .currentLeft)

        func isLocal(_ s: UsageSeg) -> Bool { s.deviceId.caseInsensitiveCompare(localDevice) == .orderedSame }
        let opened = segments.filter { touches($0, today) }.min {
            isLocal($0) != isLocal($1) ? isLocal($0) : $0.start < $1.start
        }
        return Daily(
            appId: t.group, name: UsageRank.nameOf(apps: apps, group: t.group), rule: t.rule, done: done,
            playingNow: segments.contains { $0.open }, playedSeconds: played(today),
            openedUtc: opened?.start, deviceId: opened?.deviceId,
            gameDayStartUtc: today.start, nextResetUtc: today.end, resetMinute: t.minute, cells: cells
        )
    }

    /// Whether the game was open at any moment of `day`. A Session still open at the reset itself touches the new Game day at
    /// once, before it has any time in it; one that ended at the reset does not.
    private static func touches(_ s: UsageSeg, _ day: GameDay) -> Bool {
        s.start < day.end && (s.end > day.start || s.start >= day.start || (s.open && s.end == day.start))
    }
}

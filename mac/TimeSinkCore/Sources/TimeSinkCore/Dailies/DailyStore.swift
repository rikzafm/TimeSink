import Foundation

/// Reads and writes `app_dailies`. A row belongs to one app but speaks for its whole group: the newest row among the members
/// wins (then the Main app's), and a write always goes to the Main app. So merging, unmerging and "make main" need not move rows.
public enum DailyStore {
    /// What is stored for the group `appId` counts under, or nil when its Daily was never set up.
    public static func get(db: SQLiteDatabase, appId: Int64) throws -> DailySetup? {
        let apps = try groups(db: db)
        // A Retired app is in no group here: it answers for itself.
        return apps.containsKey(appId) ? try load(db: db, apps: apps)[apps.groupOf(appId)] : try rows(db: db)[appId]?.setup
    }

    /// Stores the Daily of the group `appId` counts under, on its Main app, as changed at `nowUtc`, or one second after the
    /// group's newest row when that is not later: an edit always beats what this device already had, also a second one in the
    /// same second and one made after reading a file from a device whose clock runs ahead.
    public static func save(db: SQLiteDatabase, appId: Int64, setup: DailySetup, nowUtc: Int64) throws {
        if let m = setup.resetMinute, !(0...1439).contains(m) {
            throw SQLiteError.generic("A Daily reset is 0 to 1439 minutes after midnight, not \(m).")
        }
        try db.transaction {
            let apps = try groups(db: db)
            let main = apps.groupOf(appId)
            let newest = try rows(db: db).filter { $0.key == main || (apps.containsKey($0.key) && apps.groupOf($0.key) == main) }.values.map(\.updatedUtc).max()
            let stmt = try db.prepare("""
                INSERT INTO app_dailies (app_id, enabled, reset_minute, done_rule, updated_utc) VALUES (?1, ?2, ?3, ?4, ?5)
                ON CONFLICT(app_id) DO UPDATE SET enabled = excluded.enabled, reset_minute = excluded.reset_minute,
                    done_rule = excluded.done_rule, updated_utc = excluded.updated_utc;
                """)
            try stmt.bind(int64: main, at: 1)
            try stmt.bind(int64: setup.enabled ? 1 : 0, at: 2)
            if let m = setup.resetMinute { try stmt.bind(int64: Int64(m), at: 3) } else { try stmt.bindNull(at: 3) }
            try stmt.bind(text: setup.rule.rawValue, at: 4)
            try stmt.bind(int64: max(nowUtc, newest.map { $0 + 1 } ?? nowUtc), at: 5)
            _ = try stmt.step()
        }
    }

    /// Tracked Gacha games whose Daily was never set up and that are not in `skipped`, by name: what the setup card offers.
    public static func unset(db: SQLiteDatabase, skipped: Set<Int64>) throws -> [GameToSetUp] {
        let apps = try groups(db: db)
        let stored = try load(db: db, apps: apps)
        return Set(apps.values.map(\.group))
            .filter { group in
                stored[group] == nil && UsageRank.kindOf(apps: apps, group: group) == .gacha
                    // Any member, so a skipped game stays skipped when another app of its group becomes the Main app.
                    && !apps.members(group: group).contains { skipped.contains($0.id) }
            }
            .map { GameToSetUp(appId: $0, name: UsageRank.nameOf(apps: apps, group: $0)) }
            .sorted { DailiesQuery.byName($0.name, $1.name) ?? ($0.appId < $1.appId) }
    }

    /// The apps a Daily is read over: tracked ones, from every device whatever the Device scope shows.
    static func groups(db: SQLiteDatabase) throws -> AppGroups {
        try AppGroups.load(db: db, deviceScope: .all)
    }

    /// The effective setup of every group in `apps` that has a stored row, by group.
    static func load(db: SQLiteDatabase, apps: AppGroups) throws -> [Int64: DailySetup] {
        try loadRows(db: db, apps: apps).mapValues(\.setup)
    }

    /// `load` with the time each setup was last changed.
    static func loadRows(db: SQLiteDatabase, apps: AppGroups) throws -> [Int64: Row] {
        var best: [Int64: (id: Int64, row: Row)] = [:]
        for (id, row) in try rows(db: db) where apps.containsKey(id) {
            let group = apps.groupOf(id)
            if let b = best[group] {
                let newer = row.updatedUtc > b.row.updatedUtc
                let tieWon = row.updatedUtc == b.row.updatedUtc && b.id != group && (id == group || id < b.id)
                guard newer || tieWon else { continue }
            }
            best[group] = (id, row)
        }
        return best.mapValues(\.row)
    }

    struct Row {
        let setup: DailySetup
        let updatedUtc: Int64
    }

    private static func rows(db: SQLiteDatabase) throws -> [Int64: Row] {
        let stmt = try db.prepare("SELECT app_id, enabled, reset_minute, done_rule, updated_utc FROM app_dailies;")
        var rows: [Int64: Row] = [:]
        while try stmt.step() {
            rows[stmt.columnInt64(at: 0)] = Row(
                setup: DailySetup(
                    enabled: stmt.columnInt64(at: 1) != 0,
                    resetMinute: stmt.columnIsNull(at: 2) ? nil : Int(stmt.columnInt64(at: 2)),
                    rule: DoneRule(rawValue: stmt.columnText(at: 3) ?? "") ?? .open
                ),
                updatedUtc: stmt.columnInt64(at: 4)
            )
        }
        return rows
    }
}

/// A Gacha game without a stored Daily, as the setup card lists it.
public struct GameToSetUp: Sendable, Equatable, Identifiable {
    public let appId: Int64
    public let name: String

    public var id: Int64 { appId }
}

import Foundation

/// Removes a device with everything recorded on it, and leaves the other devices' apps whole.
public enum DeviceHistory {
    /// Deletes the device's apps with their Sessions, usage, icons, goals and Dailies, the device itself and its import
    /// fingerprint, in one transaction. A group whose Main app goes gets a new one first, and a reset time stored on an app
    /// that goes moves to the Main app that stays when it is the newer one. The caller rebuilds `daily_usage`.
    public static func delete(db: SQLiteDatabase, deviceId: String) throws {
        func run(_ sql: String, _ ids: Int64...) throws {
            let stmt = try db.prepare(sql)
            if sql.contains(":dev") { try stmt.bind(text: deviceId, at: 1) }
            for (i, id) in ids.enumerated() { try stmt.bind(int64: id, at: Int32(i + 1)) }
            _ = try stmt.step()
        }

        try db.transaction {
            for (old, heir) in try heirs(db: db, deviceId: deviceId) {
                // As in make main. `added_utc` is left alone: the heir's own history begins when it was added.
                try run("""
                    UPDATE apps SET
                        kind = COALESCE((SELECT kind FROM apps WHERE id = ?1), kind),
                        is_background = (SELECT is_background FROM apps WHERE id = ?1)
                    WHERE id = ?2;
                    """, old, heir)
                try run("UPDATE OR IGNORE goals SET app_id = ?2 WHERE app_id = ?1;", old, heir)
                try run("UPDATE apps SET canonical_id = ?2 WHERE id = ?1 OR canonical_id = ?1;", old, heir)
                try run("UPDATE apps SET canonical_id = NULL WHERE id = ?1;", heir)
            }

            try run("""
                INSERT INTO app_dailies (app_id, enabled, reset_minute, done_rule, updated_utc)
                SELECT m.id, d.enabled, d.reset_minute, d.done_rule, d.updated_utc
                FROM app_dailies d JOIN apps a ON a.id = d.app_id JOIN apps m ON m.id = a.canonical_id
                WHERE a.device_id = :dev AND m.device_id <> :dev
                ORDER BY d.app_id
                ON CONFLICT(app_id) DO UPDATE SET enabled = excluded.enabled, reset_minute = excluded.reset_minute,
                    done_rule = excluded.done_rule, updated_utc = excluded.updated_utc
                WHERE excluded.updated_utc > app_dailies.updated_utc;
                """)

            for table in ["icons", "goals", "app_dailies", "sessions", "daily_usage"] {
                try run("DELETE FROM \(table) WHERE app_id IN (SELECT id FROM apps WHERE device_id = :dev);")
            }
            try run("DELETE FROM apps WHERE device_id = :dev;")
            try run("DELETE FROM devices WHERE device_id = :dev;")
            try run("DELETE FROM settings WHERE key = '\(SyncReader.fingerprintKeyPrefix)' || :dev;")
        }
    }

    /// For each Main app of the device that has Merged apps on other devices, the one of those that takes its place: tracked before retired, then the lowest id.
    private static func heirs(db: SQLiteDatabase, deviceId: String) throws -> [(old: Int64, heir: Int64)] {
        let stmt = try db.prepare("""
            SELECT m.id, c.id FROM apps c JOIN apps m ON m.id = c.canonical_id
            WHERE m.device_id = ?1 AND c.device_id <> ?1
            ORDER BY m.id, c.state <> 'tracked', c.id;
            """)
        try stmt.bind(text: deviceId, at: 1)
        var found: [(old: Int64, heir: Int64)] = []
        while try stmt.step() {
            let old = stmt.columnInt64(at: 0)
            if found.last?.old != old { found.append((old, stmt.columnInt64(at: 1))) }
        }
        return found
    }
}

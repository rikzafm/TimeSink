import Foundation

/// Adds `app_dailies`: when a Gacha app's Daily resets and what makes it done. Also forgets which sync files were imported,
/// so a file read before this version is read again with its dailies. The snapshot schema version does not follow this
/// migration (`SyncManifest.currentSchemaVersion`). Never edit once shipped.
public struct M006_AppDailies: Migration {
    public let version: Int32 = 6

    public init() {}

    public func apply(to db: SQLiteDatabase) throws {
        try db.exec("""
        CREATE TABLE IF NOT EXISTS app_dailies (
          app_id       INTEGER PRIMARY KEY REFERENCES apps(id),
          enabled      INTEGER NOT NULL DEFAULT 1,
          reset_minute INTEGER NULL CHECK (reset_minute BETWEEN 0 AND 1439),
          done_rule    TEXT NOT NULL DEFAULT 'open' CHECK (done_rule IN ('open','play10')),
          updated_utc  INTEGER NOT NULL DEFAULT 0
        );
        DELETE FROM settings WHERE key LIKE '\(SyncReader.fingerprintKeyLike)';
        """)
    }
}

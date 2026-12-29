import XCTest
import Foundation
@testable import TimeSinkCore

final class CrossPlatformDatabaseTests: XCTestCase {
    func testSchemaCompatibilityWithCSharpSchema() throws {
        let db = try SQLiteDatabase.inMemory()
        try Migrator.apply(to: db)

        XCTAssertEqual(db.userVersion, 6)

        // Verify index names match M004 in C#
        let indexesStmt = try db.prepare("SELECT name FROM sqlite_master WHERE type = 'index' ORDER BY name;")
        var indexes: [String] = []
        while try indexesStmt.step() {
            if let name = indexesStmt.columnText(at: 0) {
                indexes.append(name)
            }
        }

        XCTAssertTrue(indexes.contains("ux_apps_device_exe"))
        XCTAssertTrue(indexes.contains("ix_apps_device_bundle"))
        XCTAssertTrue(indexes.contains("ix_apps_canonical"))
        XCTAssertTrue(indexes.contains("ix_sessions_app_start"))
        XCTAssertTrue(indexes.contains("ux_sessions_app_start"))
    }

    // MARK: - Dailies in a snapshot

    /// A snapshot written by the Windows `SyncWriter` itself (TimeSink.Core with M006, run on .NET), not by this code. Device "pc":
    /// "Game" (c:\\games\\game.exe) resets at 03:00 and needs 10 minutes, changed at 1800000000, opened for 200 s before that;
    /// "Other game" has dailies turned off and no time, changed one second later.
    private static let windowsSnapshot = """
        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
        BQYAAAAAAgACAHQAAAAaBgAAAAA=
        """

    private func tempFolder() throws -> String {
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent("cross-dailies-\(UUID().uuidString)")
        try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        addTeardownBlock { try? FileManager.default.removeItem(at: dir) }
        return dir.path
    }

    func testAWindowsSnapshotWithDailiesImportsOnTheMac() throws {
        let file = try tempFolder() + "/pc.tssync"
        try XCTUnwrap(Data(base64Encoded: Self.windowsSnapshot, options: .ignoreUnknownCharacters)).write(to: URL(fileURLWithPath: file))
        let db = try SQLiteDatabase.inMemory()
        try Migrator.apply(to: db)

        XCTAssertEqual(try SyncReader.import(syncFile: file, db: db, keyManager: InMemoryKeyManager()).status, .success)

        func id(_ name: String) throws -> Int64 { try XCTUnwrap(db.scalarInt("SELECT id FROM apps WHERE display_name = '\(name)';")) }
        XCTAssertEqual(try DailyStore.get(db: db, appId: id("Game")), DailySetup(resetMinute: 180, rule: .play10))
        XCTAssertEqual(try DailyStore.get(db: db, appId: id("Other game")), DailySetup(enabled: false, resetMinute: nil))
        XCTAssertEqual(try db.scalarInt("SELECT SUM(updated_utc) FROM app_dailies;"), 3_600_000_001, "the time of each change is kept")

        let result = try DailiesQuery.run(db: db, now: Date(timeIntervalSince1970: 1_800_000_000), zone: TimeZone(secondsFromGMT: 0)!)
        XCTAssertEqual(result.left.map(\.name), ["Game"])
        XCTAssertEqual(result.left.first?.playedSeconds, 200)
        XCTAssertEqual(result.left.first?.deviceId, "pc")
    }

    /// The Mac's table has exactly the columns of the one Windows writes, and the version an older Windows reader accepts.
    func testAMacSnapshotWithDailiesHasTheSharedFormat() throws {
        let folder = try tempFolder()
        let db = try SQLiteDatabase.inMemory()
        try Migrator.apply(to: db)
        try db.exec("INSERT INTO apps (exe_path, bundle_id, display_name, added_utc, device_id, kind) SELECT '/Applications/Game.app', 'com.game', 'Game', 1700000000, value, 2 FROM settings WHERE key = 'device.id';")
        try DailyStore.save(db: db, appId: 1, setup: DailySetup(resetMinute: 300), nowUtc: 1_800_000_000)
        let mac = try SyncWriter.write(db: db, syncFolder: folder, keyManager: InMemoryKeyManager())
        let windows = folder + "/pc.tssync"
        try XCTUnwrap(Data(base64Encoded: Self.windowsSnapshot, options: .ignoreUnknownCharacters)).write(to: URL(fileURLWithPath: windows))

        func open(_ file: String, _ name: String) throws -> (manifest: SyncManifest, db: SQLiteDatabase) {
            let out = folder + "/" + name
            let unzip = Process()
            unzip.executableURL = URL(fileURLWithPath: "/usr/bin/unzip")
            unzip.arguments = ["-q", file, "-d", out]
            try unzip.run()
            unzip.waitUntilExit()
            let manifest = try JSONDecoder().decode(SyncManifest.self, from: Data(contentsOf: URL(fileURLWithPath: out + "/manifest.json")))
            return (manifest, try SQLiteDatabase(path: out + "/snapshot.db", key: nil, allowPlaintext: true))
        }
        func columns(_ db: SQLiteDatabase) throws -> [String] {
            let stmt = try db.prepare("SELECT name, type, \"notnull\", COALESCE(dflt_value, '') FROM pragma_table_info('app_dailies');")
            var out: [String] = []
            while try stmt.step() { out.append((0..<4).map { stmt.columnText(at: $0) ?? "" }.joined(separator: " ")) }
            return out
        }
        let m = try open(mac, "m"), w = try open(windows, "w")
        XCTAssertGreaterThan(db.userVersion, 5)
        for snapshot in [m, w] {
            XCTAssertEqual(snapshot.manifest.schemaVersion, 5)
            XCTAssertEqual(snapshot.db.userVersion, 5)
        }
        XCTAssertEqual(try columns(m.db).count, 7)
        XCTAssertEqual(try columns(m.db), try columns(w.db))
        XCTAssertEqual(try m.db.scalarText("SELECT exe_path || '|' || bundle_id || '|' || enabled || '|' || reset_minute || '|' || done_rule || '|' || updated_utc FROM app_dailies;"),
                       "/Applications/Game.app|com.game|1|300|open|1800000000")
        XCTAssertEqual(try m.db.scalarText("SELECT group_concat(name, ',') FROM (SELECT name FROM sqlite_master WHERE type = 'table' ORDER BY name);"),
                       "app_dailies,apps,cross_device_merges,icons,sessions", "settings are never in a snapshot")
    }
}

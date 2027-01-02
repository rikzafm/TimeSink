import XCTest
@testable import TimeSinkCore

/// A merge of two apps of one device must survive the other device's snapshot, which carries its own, older copy of any of
/// them that was edited by hand (`updated_utc > 0`) and not always of the app it is merged with.
final class MergeSurvivesSyncTests: XCTestCase {
    private let utc = TimeZone(secondsFromGMT: 0)!
    private let keys = InMemoryKeyManager()
    private let game = "/Applications/Game.app", launcher = "/Applications/Launcher.app"
    private var folder = ""
    private var mac: SQLiteDatabase!
    private var pc: SQLiteDatabase!
    private var round = 0

    override func setUpWithError() throws {
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent("merge-sync-\(UUID().uuidString)")
        try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        folder = dir.path
        mac = try device("mac", "macos", [(game, 1_700_000_000), (launcher, 0)])
        pc = try device("pc", "windows", [("c:\\other.exe", 0)])
        try sync(mac, pc)
        try sync(pc, mac)
    }

    override func tearDown() { try? FileManager.default.removeItem(atPath: folder) }

    private func device(_ id: String, _ platform: String, _ apps: [(String, Int)]) throws -> SQLiteDatabase {
        let db = try SQLiteDatabase.inMemory()
        try Migrator.apply(to: db)
        try db.exec("""
            UPDATE settings SET value = '\(id)' WHERE key IN ('device.id', 'device.name');
            UPDATE devices SET device_id = '\(id)', name = '\(id)', platform = '\(platform)';
            """)
        for (path, updated) in apps {
            try db.exec("INSERT INTO apps (exe_path, display_name, added_utc, device_id, kind, updated_utc) VALUES ('\(path)', '\(path)', 1700000000, '\(id)', 2, \(updated));")
        }
        return db
    }

    private func export(_ db: SQLiteDatabase) throws -> String {
        round += 1
        return try SyncWriter.write(db: db, syncFolder: folder, now: Date(timeIntervalSince1970: TimeInterval(1_800_000_000 + round)), keyManager: keys)
    }

    private func importing(_ file: String, _ db: SQLiteDatabase) throws {
        XCTAssertEqual(try SyncReader.import(syncFile: file, db: db, timeZone: utc, keyManager: keys).status, .success)
    }

    private func sync(_ from: SQLiteDatabase, _ to: SQLiteDatabase) throws { try importing(try export(from), to) }

    private func id(_ path: String) throws -> Int64 { try XCTUnwrap(mac.scalarInt("SELECT id FROM apps WHERE exe_path = '\(path)';")) }

    private func merged(_ db: SQLiteDatabase, _ source: String, into target: String) throws -> Bool {
        try db.scalarInt("SELECT COUNT(*) FROM apps a JOIN apps m ON m.id = a.canonical_id WHERE a.exe_path = '\(source)' AND m.exe_path = '\(target)';") == 1
    }

    func testAfterTheOtherDeviceHasReadIt() throws {
        for (source, target) in [(game, launcher), (launcher, game)] {
            try mac.exec("UPDATE apps SET canonical_id = NULL;")
            try MacAppLibrary(db: mac).merge(mainId: id(target), candidateIds: [id(source)])
            for _ in 0..<3 {
                try sync(mac, pc)
                try sync(pc, mac)
            }
            XCTAssertTrue(try merged(mac, source, into: target))
            XCTAssertTrue(try merged(pc, source, into: target))
        }
    }

    func testAnOlderFileUndoesNeitherAMergeNorAnUnmerge() throws {
        try mac.exec("UPDATE apps SET updated_utc = 1700000000 WHERE device_id = 'mac';")
        try sync(mac, pc)
        let beforeMerge = try export(pc)
        try MacAppLibrary(db: mac).merge(mainId: id(launcher), candidateIds: [id(game)])
        try importing(beforeMerge, mac)
        XCTAssertTrue(try merged(mac, game, into: launcher))

        try sync(mac, pc)
        let beforeUnmerge = try export(pc)
        try MacAppLibrary(db: mac).unmerge(appId: id(game))
        try importing(beforeUnmerge, mac)
        XCTAssertFalse(try merged(mac, game, into: launcher))
    }
}

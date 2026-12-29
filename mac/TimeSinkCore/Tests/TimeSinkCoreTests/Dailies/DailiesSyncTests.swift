import XCTest
@testable import TimeSinkApp
@testable import TimeSinkCore

/// Reset times travelling between two databases that import each other's snapshot, with one game tracked on both.
final class DailiesSyncTests: XCTestCase {
    private let now: Int64 = 1_800_000_000
    private let atThree = DailySetup(resetMinute: 180, rule: .play10)
    private let atFive = DailySetup(enabled: false, resetMinute: 300)
    private let utc = TimeZone(secondsFromGMT: 0)!
    private let keys = InMemoryKeyManager()
    private var folder = ""
    private var pc: SQLiteDatabase!
    private var mac: SQLiteDatabase!
    private var round: Int64 = 0

    override func setUpWithError() throws {
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent("dailies-sync-\(UUID().uuidString)")
        try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        folder = dir.path
        pc = try device("pc", "windows", "c:\\game.exe", "")
        mac = try device("mac", "macos", "/Applications/Game.app", "com.game")
        try exchange()
        try MacAppLibrary(db: mac).merge(mainId: own(mac, "mac"), candidateIds: [own(mac, "pc")])
        try importing(try export(mac), pc) // before the PC exports again, which would undo a merge it has not seen
        XCTAssertNotNil(try pc.scalarInt("SELECT canonical_id FROM apps WHERE device_id = 'pc';"), "the merge reached the other side")
    }

    override func tearDown() { try? FileManager.default.removeItem(atPath: folder) }

    private func device(_ id: String, _ platform: String, _ exe: String, _ bundle: String) throws -> SQLiteDatabase {
        let db = try SQLiteDatabase.inMemory()
        try Migrator.apply(to: db)
        try db.exec("""
            UPDATE settings SET value = '\(id)' WHERE key IN ('device.id', 'device.name');
            UPDATE devices SET device_id = '\(id)', name = '\(id)', platform = '\(platform)';
            INSERT INTO apps (exe_path, bundle_id, display_name, added_utc, device_id, kind) VALUES ('\(exe)', '\(bundle)', 'Game', 1700000000, '\(id)', 2);
            """)
        return db
    }

    private func export(_ db: SQLiteDatabase) throws -> String {
        round += 1
        return try SyncWriter.write(db: db, syncFolder: folder, now: Date(timeIntervalSince1970: TimeInterval(now + round)), keyManager: keys)
    }

    private func importing(_ file: String, _ db: SQLiteDatabase) throws {
        XCTAssertEqual(try SyncReader.import(syncFile: file, db: db, timeZone: utc, keyManager: keys).status, .success)
    }

    private func exchange() throws {
        try importing(try export(pc), mac)
        try importing(try export(mac), pc)
    }

    private func own(_ db: SQLiteDatabase, _ device: String) throws -> Int64 {
        try XCTUnwrap(db.scalarInt("SELECT id FROM apps WHERE device_id = '\(device)';"))
    }

    private func stored(_ db: SQLiteDatabase, _ device: String) throws -> DailySetup? { try DailyStore.get(db: db, appId: own(db, device)) }

    private func rows(_ db: SQLiteDatabase) throws -> [String] {
        let stmt = try db.prepare("SELECT a.device_id, d.enabled, d.reset_minute, d.done_rule, d.updated_utc FROM app_dailies d JOIN apps a ON a.id = d.app_id ORDER BY 1;")
        var out: [String] = []
        while try stmt.step() { out.append((0..<5).map { stmt.columnText(at: $0) ?? "null" }.joined(separator: "|")) }
        return out
    }

    func testAResetTimeSetOnOneDeviceAppearsOnTheOther() throws {
        try DailyStore.save(db: pc, appId: own(pc, "pc"), setup: atThree, nowUtc: now)
        try exchange()
        XCTAssertEqual(try stored(mac, "mac"), atThree)
        XCTAssertEqual(try stored(mac, "pc"), atThree)
    }

    func testANewerEditOnTheOtherDeviceWinsAndAnUnseenOlderOneDoesNot() throws {
        try DailyStore.save(db: pc, appId: own(pc, "pc"), setup: atThree, nowUtc: now)
        try exchange()
        try DailyStore.save(db: mac, appId: own(mac, "mac"), setup: atFive, nowUtc: now + 10)
        try exchange()
        XCTAssertEqual(try stored(pc, "pc"), atFive)
        XCTAssertEqual(try stored(mac, "mac"), atFive)

        // Now the Mac edits again, and the PC changes something earlier without having seen that.
        let atSix = DailySetup(resetMinute: 360)
        try DailyStore.save(db: mac, appId: own(mac, "mac"), setup: atSix, nowUtc: now + 100)
        try DailyStore.save(db: pc, appId: own(pc, "pc"), setup: atThree, nowUtc: now + 50)
        try exchange()
        XCTAssertEqual(try stored(mac, "mac"), atSix)
        XCTAssertEqual(try stored(pc, "pc"), atSix)
    }

    func testAnEditMadeAfterSeeingANewerOneWinsAlsoWithAClockThatRunsBehind() throws {
        try DailyStore.save(db: mac, appId: own(mac, "mac"), setup: atFive, nowUtc: now + 1000)
        try exchange()
        XCTAssertEqual(try stored(pc, "pc"), atFive)
        try exchange()
        try DailyStore.save(db: pc, appId: own(pc, "pc"), setup: atThree, nowUtc: now)
        try exchange()
        XCTAssertEqual(try stored(pc, "pc"), atThree)
        XCTAssertEqual(try stored(mac, "mac"), atThree)
    }

    func testTheSecondOfTwoEditsInOneSecondArrivesAfterTheFirstWasImported() throws {
        try DailyStore.save(db: pc, appId: own(pc, "pc"), setup: atThree, nowUtc: now)
        try importing(try export(pc), mac)
        XCTAssertEqual(try stored(mac, "mac"), atThree)
        try DailyStore.save(db: pc, appId: own(pc, "pc"), setup: atFive, nowUtc: now)
        try importing(try export(pc), mac)
        XCTAssertEqual(try stored(mac, "mac"), atFive)
        XCTAssertEqual(try stored(mac, "pc"), atFive)
    }

    func testAnEqualTimeDoesNotReplaceTheLocalRow() throws {
        try DailyStore.save(db: mac, appId: own(mac, "mac"), setup: atFive, nowUtc: now)
        try DailyStore.save(db: pc, appId: own(pc, "pc"), setup: atThree, nowUtc: now)
        try importing(try export(pc), mac)
        XCTAssertEqual(try stored(mac, "mac"), atFive)
    }

    func testSeveralRoundsChangeNothingMoreAndNoDeviceRewritesTheTimeOfAChange() throws {
        try DailyStore.save(db: pc, appId: own(pc, "pc"), setup: atThree, nowUtc: now)
        try DailyStore.save(db: mac, appId: own(mac, "mac"), setup: atFive, nowUtc: now + 10)
        try exchange()
        let settled = try rows(pc)
        XCTAssertFalse(settled.isEmpty)
        XCTAssertTrue(settled.allSatisfy { $0.hasSuffix("|\(now)") || $0.hasSuffix("|\(now + 10)") }, "\(settled)")
        XCTAssertEqual(try rows(mac), settled)
        for _ in 1...3 { try exchange() }
        XCTAssertEqual(try rows(pc), settled)
        XCTAssertEqual(try rows(mac), settled)
    }

    func testReadingTheSameFileTwiceChangesNothing() throws {
        try DailyStore.save(db: pc, appId: own(pc, "pc"), setup: atThree, nowUtc: now)
        let file = try export(pc)
        try importing(file, mac)
        let before = try rows(mac)
        SyncReader.clearFingerprints(db: mac) // or it is skipped as unchanged
        try importing(file, mac)
        XCTAssertEqual(try rows(mac), before)
    }

    func testAGameOpenedOnTheOtherDeviceIsDoneAndNamesThatDevice() throws {
        try DailyStore.save(db: mac, appId: own(mac, "mac"), setup: DailySetup(resetMinute: 180), nowUtc: now)
        try pc.exec("INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc, end_reason) VALUES (\(own(pc, "pc")), \(now - 300), \(now - 200), \(now - 200), 'exit');")
        try exchange()
        let result = try DailiesQuery.run(db: mac, now: Date(timeIntervalSince1970: TimeInterval(now)), zone: utc)
        XCTAssertEqual(result.left, [])
        XCTAssertEqual(result.done.map(\.deviceId), ["pc"])
    }

    /// The path classification edits take (decision 202): no wait for the five minute timer.
    @MainActor
    func testAChangedDailyIsExportedRightAway() async throws {
        let path = folder + "/live.db", sync = folder + "/host", key = Data(repeating: 5, count: 32)
        try FileManager.default.createDirectory(atPath: sync, withIntermediateDirectories: true)
        let db = try SQLiteDatabase(path: path, key: key)
        try Migrator.apply(to: db)
        try db.exec("""
            INSERT INTO settings VALUES ('sync.enabled', 'true'), ('sync.folder', '\(sync)');
            INSERT INTO apps (exe_path, display_name, added_utc, device_id, kind) SELECT '/g.app', 'Game', 1700000000, value, 2 FROM settings WHERE key = 'device.id';
            """)
        let state = TimeSinkApp.AppState(db: db, syncHost: SyncHost(dbPath: path, key: key, timeZone: utc, keyManager: keys))
        let id = try XCTUnwrap(db.scalarText("SELECT value FROM settings WHERE key = 'device.id';"))
        XCTAssertFalse(FileManager.default.fileExists(atPath: sync + "/\(id).tssync"))

        state.saveDaily(appId: 1, atThree)

        for _ in 0..<100 where !FileManager.default.fileExists(atPath: sync + "/\(id).tssync") { try await Task.sleep(nanoseconds: 50_000_000) }
        let other = try device("other", "windows", "c:\\other.exe", "") // the two in setUp already know each other, and only two are supported
        try importing(sync + "/\(id).tssync", other)
        let there = try XCTUnwrap(other.scalarInt("SELECT id FROM apps WHERE exe_path = '/g.app';"))
        XCTAssertEqual(try DailyStore.get(db: other, appId: there), atThree)
    }

    // MARK: - Odd files

    /// The PC's snapshot with its database changed by `sql` and its manifest made to match.
    private func tampered(_ sql: String, schemaVersion: Int32 = 5) throws -> String {
        let file = try export(pc), dir = folder + "/t-\(UUID().uuidString)"
        func run(_ tool: String, _ args: [String]) throws {
            let p = Process()
            p.executableURL = URL(fileURLWithPath: tool)
            p.arguments = args
            try p.run()
            p.waitUntilExit()
            XCTAssertEqual(p.terminationStatus, 0)
        }
        try run("/usr/bin/unzip", ["-q", file, "-d", dir])
        let snapshot = try SQLiteDatabase(path: dir + "/snapshot.db", key: nil, allowPlaintext: true)
        try snapshot.exec("PRAGMA journal_mode = DELETE;")
        try snapshot.exec(sql)
        snapshot.close()
        let old = try JSONDecoder().decode(SyncManifest.self, from: Data(contentsOf: URL(fileURLWithPath: dir + "/manifest.json")))
        let made = SyncManifest(schemaVersion: schemaVersion, deviceId: old.deviceId, deviceName: old.deviceName, platform: old.platform, createdUtc: old.createdUtc,
                                sessionCount: old.sessionCount, hash: try BackupHash.sha256(dir + "/snapshot.db"))
        try JSONEncoder().encode(made).write(to: URL(fileURLWithPath: dir + "/manifest.json"))
        try FileManager.default.removeItem(atPath: file)
        try run("/usr/bin/zip", ["-q", "-j", file, dir + "/manifest.json", dir + "/snapshot.db"])
        return file
    }

    func testASnapshotWithoutTheTableIsNormal() throws {
        try DailyStore.save(db: mac, appId: own(mac, "mac"), setup: atThree, nowUtc: now)
        try importing(try tampered("DROP TABLE app_dailies;"), mac)
        XCTAssertEqual(try stored(mac, "mac"), atThree)
    }

    func testARowForAnUnknownAppOrWithAnInvalidValueIsIgnored() throws {
        try DailyStore.save(db: mac, appId: own(mac, "mac"), setup: atThree, nowUtc: now)
        let before = try rows(mac)
        for row in [
            "'pc', 'c:\\unknown.exe', '', 1, 60, 'open', 9999999999", "'other', 'c:\\game.exe', '', 1, 60, 'open', 9999999999",
            "'pc', 'c:\\game.exe', '', 1, 1440, 'open', 9999999999", "'pc', 'c:\\game.exe', '', 1, 'soon', 'open', 9999999999",
            "'pc', 'c:\\game.exe', '', 2, 60, 'open', 9999999999", "'pc', 'c:\\game.exe', '', 1, 60, 'tick', 9999999999",
            "'pc', 'c:\\game.exe', '', 1, 60, 'open', 'now'",
        ] {
            try importing(try tampered("INSERT INTO app_dailies VALUES (\(row));"), mac)
            XCTAssertEqual(try rows(mac), before, row)
        }
        // The same shape with nothing wrong is taken, so the rows above were refused for the reason given.
        try importing(try tampered("INSERT INTO app_dailies VALUES ('pc', 'c:\\game.exe', '', 1, 60, 'open', 9999999999);"), mac)
        XCTAssertEqual(try stored(mac, "mac"), DailySetup(resetMinute: 60))
    }

    /// The reader compares with the snapshot's own version, not with the latest migration, which is higher.
    func testASnapshotWithANewerSchemaIsRefused() throws {
        XCTAssertGreaterThan(Migrator.latestVersion, SyncManifest.currentSchemaVersion)
        let file = try tampered("SELECT 1;", schemaVersion: SyncManifest.currentSchemaVersion + 1)
        XCTAssertEqual(try SyncReader.import(syncFile: file, db: mac, timeZone: utc, keyManager: keys).status, .newerFormat)
    }
}

private enum BackupHash {
    static func sha256(_ path: String) throws -> String {
        let p = Process(), out = Pipe()
        p.executableURL = URL(fileURLWithPath: "/usr/bin/shasum")
        p.arguments = ["-a", "256", path]
        p.standardOutput = out
        try p.run()
        p.waitUntilExit()
        return String(decoding: out.fileHandleForReading.readDataToEndOfFile(), as: UTF8.self).components(separatedBy: " ")[0]
    }
}

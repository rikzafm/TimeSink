import XCTest
@testable import TimeSinkApp
@testable import TimeSinkCore

final class DailyStoreTests: XCTestCase {
    private let now: Int64 = 1_800_000_000
    private let atThree = DailySetup(resetMinute: 180, rule: .play10)
    private let atFive = DailySetup(resetMinute: 300)
    private let utc = TimeZone(secondsFromGMT: 0)!

    /// A database with the tracked Gacha apps a, b, c (ids 1, 2, 3).
    private func games(_ db: SQLiteDatabase? = nil) throws -> SQLiteDatabase {
        let db = try db ?? SQLiteDatabase.inMemory()
        try Migrator.apply(to: db)
        for app in ["a", "b", "c"] {
            try db.exec("INSERT INTO apps (exe_path, display_name, added_utc, device_id, kind) SELECT '/\(app).app', '\(app)', 1700000000, value, 2 FROM settings WHERE key = 'device.id';")
        }
        return db
    }

    private func addMac2(_ db: SQLiteDatabase) throws {
        try db.exec("INSERT INTO devices (device_id, name, platform, is_local, first_seen_utc) VALUES ('pc', 'PC', 'windows', 0, '');")
    }

    private func left(_ db: SQLiteDatabase) throws -> [String] {
        try DailiesQuery.run(db: db, now: Date(timeIntervalSince1970: TimeInterval(now)), zone: utc).left.map { "\($0.appId)|\($0.resetMinute)" }
    }

    private func rows(_ db: SQLiteDatabase, _ sql: String) throws -> [String] {
        let stmt = try db.prepare(sql)
        var out: [String] = []
        while try stmt.step() { out.append((0..<4).compactMap { stmt.columnText(at: $0) }.joined(separator: "|")) }
        return out
    }

    func testNothingIsStoredUntilSavedAndASavedSetupReadsBack() throws {
        let db = try games()
        XCTAssertNil(try DailyStore.get(db: db, appId: 1))
        try DailyStore.save(db: db, appId: 1, setup: atThree, nowUtc: now)
        XCTAssertEqual(try DailyStore.get(db: db, appId: 1), atThree)
        try DailyStore.save(db: db, appId: 1, setup: DailySetup(enabled: false, resetMinute: nil), nowUtc: now + 1)
        XCTAssertEqual(try DailyStore.get(db: db, appId: 1), DailySetup(enabled: false, resetMinute: nil))
        XCTAssertNil(try DailyStore.get(db: db, appId: 2))
    }

    func testAResetOutsideTheDayIsRefused() throws {
        let db = try games()
        for minute in [-1, 1440] {
            XCTAssertThrowsError(try DailyStore.save(db: db, appId: 1, setup: DailySetup(resetMinute: minute), nowUtc: now))
            XCTAssertThrowsError(try db.exec("INSERT INTO app_dailies VALUES (1, 1, \(minute), 'open', 0);"))
        }
        XCTAssertThrowsError(try db.exec("INSERT INTO app_dailies VALUES (1, 1, 60, 'tick', 0);"))
        XCTAssertNil(try DailyStore.get(db: db, appId: 1))
    }

    func testChangingTheTypeAwayFromGachaAndBackKeepsTheStoredSetup() throws {
        let db = try games(), lib = MacAppLibrary(db: db)
        try DailyStore.save(db: db, appId: 1, setup: atThree, nowUtc: now)
        try lib.updateApp(appId: 1, displayName: "a", kind: .game, isBackground: false)
        XCTAssertEqual(try left(db), [])
        try lib.updateApp(appId: 1, displayName: "a", kind: .gacha, isBackground: false)
        XCTAssertEqual(try left(db), ["1|180"])
        XCTAssertEqual(try DailyStore.get(db: db, appId: 1), atThree)
    }

    func testMergingKeepsTheResetTimeWhicheverAppHadIt() throws {
        let db = try games(), lib = MacAppLibrary(db: db)
        try DailyStore.save(db: db, appId: 1, setup: atThree, nowUtc: now)
        try lib.merge(mainId: 2, candidateIds: [1])
        XCTAssertEqual(try DailyStore.get(db: db, appId: 1), atThree)
        XCTAssertEqual(try DailyStore.get(db: db, appId: 2), atThree)
        XCTAssertEqual(try left(db), ["2|180"])
    }

    func testTheOneChangedLastWinsInAMerge() throws {
        let db = try games(), lib = MacAppLibrary(db: db)
        try DailyStore.save(db: db, appId: 1, setup: atFive, nowUtc: now)
        try DailyStore.save(db: db, appId: 2, setup: atThree, nowUtc: now + 1)
        try lib.merge(mainId: 1, candidateIds: [2])
        XCTAssertEqual(try DailyStore.get(db: db, appId: 1), atThree)
        // Rows did not move: unmerging gives each its own back.
        try lib.unmerge(appId: 2)
        XCTAssertEqual(try DailyStore.get(db: db, appId: 1), atFive)
        XCTAssertEqual(try DailyStore.get(db: db, appId: 2), atThree)
    }

    func testAChangeOnAMergedAppGoesToTheMainApp() throws {
        let db = try games(), lib = MacAppLibrary(db: db)
        try lib.merge(mainId: 1, candidateIds: [2])
        try DailyStore.save(db: db, appId: 2, setup: atThree, nowUtc: now)
        XCTAssertEqual(try rows(db, "SELECT app_id, updated_utc FROM app_dailies;"), ["1|\(now)"])
        try lib.unmerge(appId: 2)
        XCTAssertEqual(try DailyStore.get(db: db, appId: 1), atThree)
        XCTAssertNil(try DailyStore.get(db: db, appId: 2))
    }

    func testSavesInOneSecondGetIncreasingTimes() throws {
        let db = try games()
        var times: [Int64] = []
        for minute in [60, 120, 180] {
            try DailyStore.save(db: db, appId: 1, setup: DailySetup(resetMinute: minute), nowUtc: now)
            times.append(try XCTUnwrap(db.scalarInt("SELECT updated_utc FROM app_dailies WHERE app_id = 1;")))
        }
        XCTAssertEqual(times, [now, now + 1, now + 2])
        try DailyStore.save(db: db, appId: 1, setup: atThree, nowUtc: now + 60)
        XCTAssertEqual(try db.scalarInt("SELECT updated_utc FROM app_dailies WHERE app_id = 1;"), now + 60, "the clock again once it is ahead")
        try DailyStore.save(db: db, appId: 2, setup: atThree, nowUtc: now)
        XCTAssertEqual(try db.scalarInt("SELECT updated_utc FROM app_dailies WHERE app_id = 2;"), now, "another game's time does not matter")
    }

    func testASaveWinsOverAMembersRowWithALaterTime() throws {
        let db = try games(), lib = MacAppLibrary(db: db)
        try DailyStore.save(db: db, appId: 2, setup: atFive, nowUtc: now + 500)
        try lib.merge(mainId: 1, candidateIds: [2])
        try DailyStore.save(db: db, appId: 1, setup: atThree, nowUtc: now)
        XCTAssertEqual(try DailyStore.get(db: db, appId: 1), atThree)
        XCTAssertEqual(try rows(db, "SELECT app_id, updated_utc FROM app_dailies ORDER BY 1;"), ["1|\(now + 501)", "2|\(now + 500)"])
    }

    func testAStoppedAppCountsOnlyItsOwnRow() throws {
        let db = try games()
        try DailyStore.save(db: db, appId: 1, setup: atFive, nowUtc: now)
        try DailyStore.save(db: db, appId: 2, setup: atFive, nowUtc: now + 500)
        try MacAppLibrary(db: db).stopTracking(appId: 1)
        try DailyStore.save(db: db, appId: 1, setup: atThree, nowUtc: now)
        XCTAssertEqual(try DailyStore.get(db: db, appId: 1), atThree)
        XCTAssertEqual(try db.scalarInt("SELECT updated_utc FROM app_dailies WHERE app_id = 1;"), now + 1)
    }

    func testMakeMainKeepsTheResetTimeAndALaterChangeWins() throws {
        let db = try games(), lib = MacAppLibrary(db: db)
        try lib.merge(mainId: 1, candidateIds: [2])
        try DailyStore.save(db: db, appId: 1, setup: atThree, nowUtc: now)
        XCTAssertTrue(try lib.makeMain(aliasId: 2))
        XCTAssertEqual(try left(db), ["2|180"])
        try DailyStore.save(db: db, appId: 1, setup: atFive, nowUtc: now + 1)
        XCTAssertEqual(try left(db), ["2|300"])
    }

    func testStoppingAGameHidesItsDailyAndTrackingItAgainBringsItBack() throws {
        let db = try games()
        try DailyStore.save(db: db, appId: 1, setup: atThree, nowUtc: now)
        try MacAppLibrary(db: db).stopTracking(appId: 1)
        XCTAssertEqual(try left(db), [])
        XCTAssertEqual(try DailyStore.get(db: db, appId: 1), atThree)
        try db.exec("UPDATE apps SET state = 'tracked' WHERE id = 1;")
        XCTAssertEqual(try left(db), ["1|180"])
    }

    func testAnOpenSessionOfAnAppThatIsNotRunningCountsOnlyToItsLastHeartbeat() throws {
        let db = try games()
        try DailyStore.save(db: db, appId: 1, setup: atFive, nowUtc: now)
        let reset = try DailiesQuery.run(db: db, now: Date(timeIntervalSince1970: TimeInterval(now)), zone: utc).left[0].gameDayStartUtc
        try db.exec("INSERT INTO sessions (app_id, start_utc, last_seen_utc) VALUES (1, \(reset - 600), \(reset - 60));")
        let after = Date(timeIntervalSince1970: TimeInterval(reset + 5))
        XCTAssertEqual(try DailiesQuery.run(db: db, now: after, zone: utc, running: [1]).done.map(\.playingNow), [true])
        XCTAssertEqual(try DailiesQuery.run(db: db, now: after, zone: utc, running: []).left.map(\.playingNow), [false])
    }

    /// However old the Session, also for the check that reads one Game day, and also on a Merged app. One that starts later does not count yet.
    func testEverOpenedAndWhenTheDailyWasChanged() throws {
        let db = try games(), lib = MacAppLibrary(db: db)
        for id in 1...3 { try DailyStore.save(db: db, appId: Int64(id), setup: atFive, nowUtc: now + Int64(id)) }
        try db.exec("INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc) VALUES (1, 1000, 1100, 1100), (2, \(now + 60), NULL, \(now + 60));")
        func read(at second: Int64) throws -> [String] {
            try DailiesQuery.run(db: db, now: Date(timeIntervalSince1970: TimeInterval(second)), zone: utc, days: 1).all.sorted { $0.appId < $1.appId }.map { "\($0.appId) \($0.everOpened) \($0.changedUtc - now)" }
        }
        XCTAssertEqual(try read(at: now + 59), ["1 true 1", "2 false 2", "3 false 3"])
        XCTAssertEqual(try read(at: now + 60), ["1 true 1", "2 true 2", "3 false 3"])
        try lib.merge(mainId: 3, candidateIds: [1])
        XCTAssertEqual(try read(at: now + 59), ["2 false 2", "3 true 3"])
    }

    func testEverOpenedLooksIntoTheIndexOncePerApp() throws {
        let db = try games()
        let plan = try rows(db, "EXPLAIN QUERY PLAN " + DailiesQuery.everOpenedSql.replacingOccurrences(of: "?1", with: "\(now)")).joined(separator: "\n")
        let sessions = plan.components(separatedBy: "\n").filter { $0.contains(" sessions ") }
        XCTAssertEqual(sessions.count, 1, plan)
        XCTAssertTrue(sessions.allSatisfy { $0.contains("SEARCH") && $0.contains("COVERING INDEX") && $0.contains("(app_id=? AND start_utc<?)") }, plan)
    }

    // MARK: - The setup card's list

    func testOnlyUnsetTrackedGachaGamesAreOffered() throws {
        let db = try games(), lib = MacAppLibrary(db: db)
        XCTAssertEqual(try DailyStore.unset(db: db, skipped: []).map(\.appId), [1, 2, 3])
        XCTAssertEqual(try DailyStore.unset(db: db, skipped: [1]).map(\.appId), [2, 3])
        try DailyStore.save(db: db, appId: 2, setup: DailySetup(enabled: false, resetMinute: nil), nowUtc: now)
        XCTAssertEqual(try DailyStore.unset(db: db, skipped: [1]).map(\.appId), [3])
        try lib.updateApp(appId: 3, displayName: "c", kind: .game, isBackground: false)
        XCTAssertEqual(try DailyStore.unset(db: db, skipped: [1]), [])
    }

    func testASkippedGameStaysSkippedWhenAnotherAppOfItsGroupBecomesMain() throws {
        let db = try games(), lib = MacAppLibrary(db: db)
        try lib.merge(mainId: 1, candidateIds: [2])
        XCTAssertTrue(try lib.makeMain(aliasId: 2))
        XCTAssertEqual(try DailyStore.unset(db: db, skipped: [1]).map(\.appId), [3])
    }

    // MARK: - Settings

    func testMissingAndInvalidSettingsReadAsTheirDefaults() throws {
        let db = try games()
        XCTAssertEqual(ReminderSettings(db: db), ReminderSettings(enabled: true, eveningMinute: 1260, lastCallHours: 1, remindLater: true))
        XCTAssertEqual(DailySettings.skipped(db), [])
        for (key, value) in [("dailies.enabled", "maybe"), ("dailies.evening", "21:30"), ("dailies.lastCall", "4"), ("dailies.remindLater", "1"), ("dailies.skipped", "1,x")] {
            DailySettings.set(db, key, value)
        }
        XCTAssertEqual(ReminderSettings(db: db), ReminderSettings())
        XCTAssertEqual(DailySettings.skipped(db), [])
        DailySettings.set(db, "dailies.evening", "Off")
        XCTAssertNil(ReminderSettings(db: db).eveningMinute)
        DailySettings.setSkipped(db, [3, 1])
        XCTAssertEqual(DailySettings.text(db, "dailies.skipped"), "1,3")
        XCTAssertEqual(DailySettings.skipped(db), [1, 3])
        for e in ReminderSettings.evenings {
            DailySettings.set(db, "dailies.evening", e)
            XCTAssertEqual(ReminderSettings.stored(eveningMinute: ReminderSettings(db: db).eveningMinute), e)
        }
    }

    // MARK: - Restore and deletion

    private func file(_ name: String) throws -> String {
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent("dailies-\(UUID().uuidString)")
        try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        addTeardownBlock { try? FileManager.default.removeItem(at: dir) }
        return dir.appendingPathComponent(name).path
    }

    private let key = Data(repeating: 7, count: 32)

    func testAMergeRestoreCopiesRowsAndTheNewerOneWins() throws {
        let backupPath = try file("other.db"), livePath = try file("live.db"), snap = try file("other.timesink")
        let backup = try games(SQLiteDatabase(path: backupPath, key: key))
        for id in 1...3 { try DailyStore.save(db: backup, appId: Int64(id), setup: atThree, nowUtc: now) }
        backup.close()
        try BackupService.create(dbPath: backupPath, destFile: snap, key: key)

        let live = try SQLiteDatabase(path: livePath, key: key)
        try Migrator.apply(to: live)
        for app in ["b", "a"] { // ids differ from the backup's
            try live.exec("INSERT INTO apps (exe_path, display_name, added_utc, device_id, kind) SELECT '/\(app).app', '\(app)', 1700000000, value, 2 FROM settings WHERE key = 'device.id';")
        }
        try DailyStore.save(db: live, appId: 1, setup: atFive, nowUtc: now + 10)
        try DailyStore.save(db: live, appId: 2, setup: atFive, nowUtc: now - 10)
        let sql = "SELECT a.display_name, d.reset_minute, d.done_rule, d.updated_utc FROM app_dailies d JOIN apps a ON a.id = d.app_id ORDER BY 1;"
        for _ in 1...2 {
            _ = try BackupService.merge(backupFile: snap, dbPath: livePath, zone: utc, key: key)
            XCTAssertEqual(try rows(live, sql), ["a|180|play10|\(now)", "b|300|open|\(now + 10)", "c|180|play10|\(now)"])
        }
    }

    /// The name says nothing about Gacha, so the Daily depends on the type the user chose.
    func testAMergeRestoreIntoAnEmptyDatabaseKeepsATypeSetByHand() throws {
        let backupPath = try file("other.db"), livePath = try file("live.db"), snap = try file("other.timesink")
        let backup = try games(SQLiteDatabase(path: backupPath, key: key)), lib = MacAppLibrary(db: backup)
        try backup.exec("UPDATE apps SET kind = NULL;")
        try lib.updateApp(appId: 1, displayName: "a", kind: .gacha, isBackground: true)
        try backup.exec("UPDATE apps SET updated_utc = 77 WHERE id = 1;")
        try DailyStore.save(db: backup, appId: 1, setup: atThree, nowUtc: now)
        backup.close()
        try BackupService.create(dbPath: backupPath, destFile: snap, key: key)

        let live = try SQLiteDatabase(path: livePath, key: key)
        try Migrator.apply(to: live)
        XCTAssertEqual(try BackupService.merge(backupFile: snap, dbPath: livePath, zone: utc, key: key).appsAdded, 3)
        XCTAssertEqual(try left(live).count, 1)
        XCTAssertEqual(try rows(live, "SELECT display_name, kind, is_background, updated_utc FROM apps ORDER BY 1;"), ["a|2|1|77", "b|0|0", "c|0|0"], "a type never set stays unset")

        // An app that is already here keeps its own values.
        try MacAppLibrary(db: live).updateApp(appId: 1, displayName: "a", kind: .game, isBackground: false)
        let before = try rows(live, "SELECT display_name, kind, is_background, updated_utc FROM apps ORDER BY 1;")
        _ = try BackupService.merge(backupFile: snap, dbPath: livePath, zone: utc, key: key)
        XCTAssertEqual(try rows(live, "SELECT display_name, kind, is_background, updated_utc FROM apps ORDER BY 1;"), before)
    }

    func testAReplaceRestoreBringsTheDailiesBack() throws {
        let path = try file("live.db"), snap = try file("snap.timesink"), safety = try file("backups")
        let db = try games(SQLiteDatabase(path: path, key: key))
        try DailyStore.save(db: db, appId: 1, setup: atThree, nowUtc: now)
        try BackupService.create(dbPath: path, destFile: snap, key: key)
        try DailyStore.save(db: db, appId: 1, setup: atFive, nowUtc: now + 1)
        try DailyStore.save(db: db, appId: 2, setup: atFive, nowUtc: now + 1)
        db.close()
        _ = try BackupService.replace(backupFile: snap, dbPath: path, safetyFolder: safety, now: Date(), zone: utc, key: key)
        let back = try SQLiteDatabase(path: path, key: key)
        XCTAssertEqual(try DailyStore.get(db: back, appId: 1), atThree)
        XCTAssertNil(try DailyStore.get(db: back, appId: 2))
    }

    /// Also covers a stored icon, which blocks this delete on Windows; the Mac clears icons first.
    @MainActor
    func testDeletingADevicesHistoryAlsoDeletesTheDailiesOfItsApps() throws {
        let db = try games()
        try addMac2(db)
        try db.exec("UPDATE apps SET device_id = 'pc' WHERE id = 2; INSERT INTO icons VALUES (2, x'01', 'h');")
        try DailyStore.save(db: db, appId: 1, setup: atThree, nowUtc: now)
        try DailyStore.save(db: db, appId: 2, setup: atThree, nowUtc: now)
        TimeSinkApp.AppState(db: db).deleteDeviceHistory(deviceId: "pc")
        XCTAssertEqual(try rows(db, "SELECT app_id FROM app_dailies;"), ["1"])
        XCTAssertEqual(try db.scalarInt("SELECT COUNT(*) FROM devices WHERE device_id = 'pc';"), 0)
    }

    // MARK: - M006

    func testAVersion5DatabaseGainsTheTableAndKeepsItsData() throws {
        let db = try SQLiteDatabase.inMemory()
        try Migrator.apply(to: db, migrations: Migrator.shipped.filter { $0.version <= 5 })
        XCTAssertEqual(db.userVersion, 5)
        try db.exec("""
            INSERT INTO apps (id, exe_path, display_name, added_utc, device_id, kind, updated_utc) SELECT 1, '/a.app', 'a', 100, value, 2, 50 FROM settings WHERE key = 'device.id';
            INSERT INTO apps (id, exe_path, display_name, added_utc, device_id, canonical_id) SELECT 2, '/b.app', 'b', 200, value, 1 FROM settings WHERE key = 'device.id';
            INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc, end_reason) VALUES (1, 1000, 2000, 2000, 'exit'), (2, 3000, NULL, 3100, NULL);
            INSERT INTO daily_usage VALUES (1, '1970-01-01', 1000);
            INSERT INTO icons VALUES (1, x'01', 'h');
            INSERT INTO settings VALUES ('ui.theme', 'Dark'), ('sync.last_import_utc', '7'), ('sync.imported.pc-1', 'abc:2026');
            """)
        func data() throws -> [[String]] {
            try ["SELECT id, exe_path, kind, updated_utc FROM apps ORDER BY id;", "SELECT app_id, start_utc, end_utc, last_seen_utc FROM sessions ORDER BY id;",
                 "SELECT app_id, day, seconds FROM daily_usage;", "SELECT app_id, hash FROM icons;", "SELECT device_id, name FROM devices;"].map { try rows(db, $0) }
        }
        let before = try data()

        try Migrator.apply(to: db)
        XCTAssertEqual(db.userVersion, 6)
        XCTAssertEqual(try data(), before)
        XCTAssertEqual(try db.scalarInt("SELECT COUNT(*) FROM app_dailies;"), 0)
        XCTAssertEqual(try rows(db, "SELECT key, value FROM settings WHERE key IN ('ui.theme', 'sync.last_import_utc') ORDER BY key;"), ["sync.last_import_utc|7", "ui.theme|Dark"])
        XCTAssertEqual(try db.scalarInt("SELECT COUNT(*) FROM settings WHERE key LIKE 'sync.imported.%';"), 0, "a file imported before is read again, with its dailies")
        XCTAssertEqual(try rows(db, "PRAGMA foreign_key_check;"), [])

        // Twice is safe, the ordinary way and forced.
        try db.exec("INSERT INTO app_dailies VALUES (1, 0, 180, 'play10', 42);")
        try Migrator.apply(to: db)
        try M006_AppDailies().apply(to: db)
        XCTAssertEqual(try data(), before)
        XCTAssertEqual(try rows(db, "SELECT app_id, enabled, reset_minute, done_rule FROM app_dailies;"), ["1|0|180|play10"])
    }
}

import XCTest
@testable import TimeSinkApp
@testable import TimeSinkCore

/// Deleting one device's history while apps of both are merged.
final class DeviceHistoryTests: XCTestCase {
    private var db: SQLiteDatabase!

    override func setUpWithError() throws {
        db = try SQLiteDatabase.inMemory()
        try Migrator.apply(to: db)
        try db.exec("""
            UPDATE settings SET value = 'mac' WHERE key = 'device.id';
            UPDATE devices SET device_id = 'mac', name = 'Mac';
            INSERT INTO devices (device_id, name, platform, is_local, first_seen_utc) VALUES ('pc', 'PC', 'windows', 0, '');
            INSERT INTO settings VALUES ('sync.imported.pc', 'x'), ('sync.imported.other', 'y');
            """)
    }

    /// Each app has one Session at its id * 1000, an icon, and usage.
    private func app(_ id: Int, _ device: String, main: Int? = nil, kind: String = "2", state: String = "tracked", background: Int = 0) throws {
        try db.exec("""
            INSERT INTO apps (id, exe_path, display_name, added_utc, device_id, canonical_id, kind, state, is_background)
              VALUES (\(id), 'app\(id)', 'App \(id)', \(id), '\(device)', \(main.map(String.init) ?? "NULL"), \(kind), '\(state)', \(background));
            INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc, end_reason) VALUES (\(id), \(id * 1000), \(id * 1000 + 500), \(id * 1000 + 500), 'exit');
            INSERT INTO daily_usage VALUES (\(id), '1970-01-01', 500);
            INSERT INTO icons VALUES (\(id), x'01', 'h');
            """)
    }

    private func daily(_ id: Int, _ minute: Int, at utc: Int) throws { try db.exec("INSERT INTO app_dailies VALUES (\(id), 1, \(minute), 'play10', \(utc));") }

    private func rows(_ sql: String) throws -> [String] {
        let stmt = try db.prepare(sql)
        var out: [String] = []
        while try stmt.step() { out.append((0..<5).compactMap { stmt.columnText(at: $0) }.joined(separator: "|")) }
        return out
    }

    /// Nothing of the device is left, and nothing points at what is gone.
    private func assertGone(_ device: String, left ids: [Int], file: StaticString = #filePath, line: UInt = #line) throws {
        let want = ids.map(String.init)
        XCTAssertEqual(try rows("SELECT id FROM apps ORDER BY id;"), want, file: file, line: line)
        for table in ["sessions", "daily_usage", "icons"] { XCTAssertEqual(try rows("SELECT app_id FROM \(table) ORDER BY 1;"), want, table, file: file, line: line) }
        XCTAssertEqual(try rows("SELECT device_id FROM devices WHERE device_id = '\(device)';"), [], file: file, line: line)
        XCTAssertEqual(try rows("PRAGMA foreign_key_check;"), [], file: file, line: line)
    }

    private let groups = "SELECT id, COALESCE(canonical_id, 'main') FROM apps ORDER BY id;"
    private let dailies = "SELECT app_id, enabled, reset_minute, done_rule, updated_utc FROM app_dailies ORDER BY 1;"

    func testAnIconAndAGoalDoNotBlockIt() throws {
        try app(1, "mac")
        try app(2, "pc")
        try daily(2, 180, at: 50)
        try db.exec("INSERT INTO goals VALUES (2, 'limit', 60), (1, 'limit', 90);")
        try DeviceHistory.delete(db: db, deviceId: "pc")
        try assertGone("pc", left: [1])
        XCTAssertEqual(try rows("SELECT app_id, seconds_per_day FROM goals;"), ["1|90"])
        XCTAssertEqual(try rows(dailies), [], "its own game, so its reset time goes too")
        XCTAssertEqual(try rows("SELECT key FROM settings WHERE key LIKE 'sync.imported.%';"), ["sync.imported.other"])
    }

    /// Either way round, whichever of the two devices goes.
    func testAMergedPairKeepsTheAppThatStays() throws {
        for (main, merged) in [("pc", "mac"), ("mac", "pc")] {
            for gone in ["pc", "mac"] {
                try setUpWithError()
                try app(1, main)
                try app(2, merged, main: 1)
                try daily(1, 180, at: 50)
                try DeviceHistory.delete(db: db, deviceId: gone)
                let stays = main == gone ? 2 : 1, name = "main on \(main), \(gone) deleted"
                try assertGone(gone, left: [stays])
                XCTAssertEqual(try rows(groups), ["\(stays)|main"], name)
                XCTAssertEqual(try rows(dailies), ["\(stays)|1|180|play10|50"], name)
                XCTAssertEqual(try rows("SELECT added_utc FROM apps;"), ["\(stays)"], name)
            }
        }
    }

    func testTheHeirTakesTheTypeTheBackgroundFlagAndTheGoals() throws {
        try app(1, "pc", kind: "2", background: 1)
        try app(2, "mac", main: 1, kind: "0")
        try db.exec("INSERT INTO goals VALUES (1, 'limit', 60), (1, 'target', 70), (2, 'target', 80);")
        try DeviceHistory.delete(db: db, deviceId: "pc")
        try assertGone("pc", left: [2])
        XCTAssertEqual(try rows("SELECT kind, is_background, added_utc FROM apps;"), ["2|1|2"])
        XCTAssertEqual(try rows("SELECT kind, seconds_per_day FROM goals WHERE app_id = 2 ORDER BY 1;"), ["limit|60", "target|80"], "its own goal is not replaced")
    }

    func testAnUnsetTypeDoesNotReplaceTheHeirsOwn() throws {
        try app(1, "pc", kind: "NULL")
        try app(2, "mac", main: 1, kind: "2")
        try DeviceHistory.delete(db: db, deviceId: "pc")
        XCTAssertEqual(try rows("SELECT kind FROM apps;"), ["2"])
    }

    func testAppsThatStayAreStillOneGroup() throws {
        try app(1, "pc")
        try app(2, "mac", main: 1, state: "retired")
        try app(3, "mac", main: 1)
        try app(4, "mac", main: 1)
        try app(5, "pc", main: 1)
        try DeviceHistory.delete(db: db, deviceId: "pc")
        try assertGone("pc", left: [2, 3, 4])
        XCTAssertEqual(try rows(groups), ["2|3", "3|main", "4|3"], "tracked before retired, then the lowest id")
    }

    func testARetiredHeirIsTakenWhenThereIsNoOther() throws {
        try app(1, "pc")
        try app(3, "mac", main: 1, state: "retired")
        try app(2, "mac", main: 1, state: "retired")
        try DeviceHistory.delete(db: db, deviceId: "pc")
        XCTAssertEqual(try rows(groups), ["2|main", "3|2"])
    }

    func testTheResetTimeOfAMergedAppThatGoesMovesOnlyWhenItIsNewer() throws {
        for (theirs, expected) in [(60, "1|1|180|play10|60"), (50, "1|1|300|play10|50"), (40, "1|1|300|play10|50")] {
            try setUpWithError()
            try app(1, "mac")
            try app(2, "pc", main: 1)
            try daily(1, 300, at: 50)
            try daily(2, 180, at: theirs)
            try DeviceHistory.delete(db: db, deviceId: "pc")
            try assertGone("pc", left: [1])
            XCTAssertEqual(try rows(dailies), [expected])
        }
    }

    /// The Main app and one of its Merged apps go; the newest of all the stored times is what the group had, and keeps.
    func testTheNewestResetTimeReachesTheHeir() throws {
        try app(1, "pc")
        try app(2, "mac", main: 1)
        try app(3, "pc", main: 1)
        try daily(1, 60, at: 10)
        try daily(2, 120, at: 20)
        try daily(3, 180, at: 30)
        let before = try DailyStore.get(db: db, appId: 1)
        try DeviceHistory.delete(db: db, deviceId: "pc")
        XCTAssertEqual(try rows(dailies), ["2|1|180|play10|30"])
        XCTAssertEqual(try DailyStore.get(db: db, appId: 2), before)
    }

    func testAFailureChangesNothing() throws {
        try app(1, "pc")
        try app(2, "mac", main: 1)
        try daily(1, 180, at: 50)
        try db.exec("CREATE TRIGGER stop BEFORE DELETE ON devices BEGIN SELECT RAISE(ABORT, 'no'); END;")
        XCTAssertThrowsError(try DeviceHistory.delete(db: db, deviceId: "pc"))
        XCTAssertEqual(try rows(groups), ["1|main", "2|1"])
        XCTAssertEqual(try rows(dailies), ["1|1|180|play10|50"])
        XCTAssertEqual(try rows("SELECT COUNT(*) FROM sessions;"), ["2"])
    }

    @MainActor
    func testFromTheDevicesScreen() throws {
        try app(1, "pc")
        try app(2, "mac", main: 1)
        try daily(1, 180, at: 50)
        let state = TimeSinkApp.AppState(db: db)
        state.deleteDeviceHistory(deviceId: "pc")
        try assertGone("pc", left: [2])
        XCTAssertFalse(state.hasMultipleDevices)
        XCTAssertEqual(state.dailies.all.map(\.appId), [2], "the game that stays keeps its Daily")
    }
}

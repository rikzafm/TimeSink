import XCTest
@testable import TimeSinkApp
@testable import TimeSinkCore

/// The layouts of Today and the two headers: how they are stored, applied and previewed.
@MainActor
final class ShellLookTests: XCTestCase {
    private var db: SQLiteDatabase!
    private var state: TimeSinkApp.AppState!

    override func setUp() async throws {
        db = try SQLiteDatabase.inMemory()
        try Migrator.apply(to: db)
        state = TimeSinkApp.AppState(db: db)
    }

    private func stored(_ key: String) throws -> String? { try db.scalarText("SELECT value FROM settings WHERE key = '\(key)';") }

    func testTheStoredNamesAreTheOnesWindowsUses() {
        XCTAssertEqual(TodayLayout.allCases.map(\.rawValue), ["Classic", "Tidy", "SideBySide", "Timeline"])
        XCTAssertEqual(HeaderStyle.allCases.map(\.rawValue), ["TwoRows", "OneRow"])
        XCTAssertEqual([SettingKeys.todayLayout, SettingKeys.header, SettingKeys.todayChartOpen], ["ui.todayLayout", "ui.header", "ui.todayChartOpen"])
    }

    func testMissingOrUnknownValuesReadAsTheDefault() {
        XCTAssertEqual(state.todayLayout, .classic)
        XCTAssertEqual(state.headerStyle, .twoRows)
        XCTAssertEqual(TodayLayout.parse("timeline"), .classic)
        XCTAssertEqual(HeaderStyle.parse("Three"), .twoRows)
    }

    func testAnAppliedLookIsStoredAndReadAgain() throws {
        state.setLook(layout: .timeline, header: .oneRow)
        state.setTodayChartOpen(true)
        XCTAssertEqual(try stored("ui.todayLayout"), "Timeline")
        XCTAssertEqual(try stored("ui.header"), "OneRow")
        let next = TimeSinkApp.AppState(db: db)
        XCTAssertEqual(next.todayLayout, .timeline)
        XCTAssertEqual(next.headerStyle, .oneRow)
        XCTAssertTrue(next.todayChartOpen)
    }

    func testEscapeLeavesThePreviewBeforeSettingsAndAppliesNothing() throws {
        state.showingSettings = true
        state.lookPicker = .todayLayout
        XCTAssertFalse(state.showsSettingsPage)
        XCTAssertTrue(state.isDrilldownOrOverlay)
        state.handleGoBack()
        XCTAssertNil(state.lookPicker)
        XCTAssertTrue(state.showingSettings)
        XCTAssertNil(try stored("ui.todayLayout"))
    }

    func testThePreviewReadsTodayWithoutLeavingTheOpenTab() {
        state.selectedTab = .week
        state.todayResult = nil
        state.refresh(.today)
        XCTAssertNotNil(state.todayResult)
        XCTAssertEqual(state.selectedTab, .week)
    }

    /// What the Timeline layout draws adds up to the times it says.
    func testTheBarsAddUpToTheUptimes() throws {
        let midnight = Int64(Calendar.current.startOfDay(for: Date()).timeIntervalSince1970)
        let now = Int64(Date().timeIntervalSince1970)
        let hour = max(60, (now - midnight) / 4)
        try db.exec("""
            INSERT INTO apps (id, exe_path, display_name, category, added_utc, device_id) VALUES (1, '/a', 'A', '', 1, '\(state.localDeviceId)');
            INSERT INTO sessions (id, app_id, start_utc, end_utc, last_seen_utc, end_reason) VALUES (1, 1, \(midnight), \(midnight + hour), \(midnight + hour), 'exit');
            """)
        let r = try TodayQuery.run(state.makeUsageContext())
        XCTAssertGreaterThan(r.uptimeSeconds, 0)
        XCTAssertEqual(r.uptimeIntervals.reduce(0) { $0 + $1.endUtc - $1.startUtc }, r.uptimeSeconds)
        for (id, up) in r.deviceUptimes ?? [:] {
            XCTAssertEqual((r.deviceIntervals[id] ?? []).reduce(0) { $0 + $1.endUtc - $1.startUtc }, up.uptimeSeconds)
        }
    }
}

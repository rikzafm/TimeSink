import XCTest
@testable import TimeSinkApp
@testable import TimeSinkCore

/// What the Dailies card, setup card, screen and App settings rely on, through `AppState`.
@MainActor
final class DailiesStateTests: XCTestCase {
    private var now: Int64 { Int64(Date().timeIntervalSince1970) }

    /// A reset that passed two hours ago, so "now" is well inside its Game day whatever the time of day.
    private var passedReset: Int {
        let c = Calendar.current.dateComponents([.hour, .minute], from: Date(timeIntervalSinceNow: -7200))
        return c.hour! * 60 + c.minute!
    }

    /// Gacha games 1 to `count` and one ordinary app after them, on this Mac, with a synced PC.
    private func makeState(games count: Int = 2) throws -> TimeSinkApp.AppState {
        let db = try SQLiteDatabase.inMemory()
        try Migrator.apply(to: db)
        try db.exec("INSERT INTO devices (device_id, name, platform, is_local, first_seen_utc) VALUES ('pc', 'Gaming PC', 'windows', 0, '');")
        for i in 1...count + 1 {
            try db.exec("INSERT INTO apps (id, exe_path, display_name, added_utc, device_id, kind) SELECT \(i), '/g\(i).app', 'Game \(i)', 1700000000, value, \(i > count ? 0 : 2) FROM settings WHERE key = 'device.id';")
        }
        return TimeSinkApp.AppState(db: db)
    }

    func testOpeningAGameMovesItToDoneWithinOneRefresh() throws {
        let state = try makeState()
        state.setUpDailies(times: [1: passedReset, 2: passedReset], skipping: [])
        XCTAssertEqual(state.dailies.left.map(\.appId), [1, 2])
        try state.db.exec("INSERT INTO sessions (app_id, start_utc, last_seen_utc) VALUES (1, \(now - 5), \(now));")
        state.refresh()
        XCTAssertEqual(state.dailies.left.map(\.appId), [2])
        XCTAssertEqual(state.dailies.done.map(\.appId), [1])
    }

    func testTheCardIsTheSameWhateverTheScopeAndTheGamesFilterShow() throws {
        let state = try makeState()
        state.setUpDailies(times: [1: passedReset, 2: passedReset], skipping: [])
        try state.db.exec("UPDATE apps SET device_id = 'pc' WHERE id = 2; INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc) VALUES (2, \(now - 600), \(now - 300), \(now - 300));")
        state.refresh()
        let expected = state.dailies
        XCTAssertEqual(expected.done.map(\.deviceId), ["pc"])
        XCTAssertEqual(DailyText.otherDevice(expected.done[0], state), "PC", "the short name")
        for scope in [DeviceScope.this, .all] {
            for _ in 1...2 {
                state.setDeviceScope(scope)
                state.toggleGamesOnly()
                XCTAssertEqual(state.dailies, expected)
            }
        }
        state.previousDay()
        state.daysBack = 3
        state.refresh()
        XCTAssertEqual(state.dailies, expected)
    }

    func testTheSetupCardStoresTheFilledGamesAndSkipsTheBlankOnes() throws {
        let state = try makeState(games: 3)
        XCTAssertEqual(state.gamesToSetUp.map(\.appId), [1, 2, 3], "not the ordinary app")
        var asked = 0
        state.onReminderWanted = { asked += 1 }
        state.setUpDailies(times: [1: 180], skipping: [2, 3])
        XCTAssertEqual(asked, 1)
        XCTAssertEqual(state.gamesToSetUp, [])
        XCTAssertEqual(state.dailies.count, 1)
        XCTAssertEqual(state.dailySetup(appId: 1), DailySetup(resetMinute: 180))
        XCTAssertNil(state.dailySetup(appId: 2), "a skipped game has nothing stored and can be set up in its App settings")
    }

    func testNotNowKeepsTheCardAwayUntilAnotherGameIsTracked() throws {
        let state = try makeState()
        var asked = 0
        state.onReminderWanted = { asked += 1 }
        state.skipDailies(state.gamesToSetUp.map(\.appId))
        XCTAssertEqual(state.gamesToSetUp, [])
        XCTAssertEqual(TimeSinkApp.AppState(db: state.db).gamesToSetUp, [], "also after a restart")
        try state.db.exec("UPDATE apps SET kind = 2 WHERE id = 3;")
        state.refresh()
        XCTAssertEqual(state.gamesToSetUp.map(\.appId), [3], "only the new one")
        XCTAssertEqual(asked, 0)
    }

    func testFoldedAndTheReminderSettingsSurviveARestart() throws {
        let state = try makeState()
        XCTAssertFalse(state.dailiesFolded)
        state.setDailiesFolded(true)
        state.setDailiesEnabled(false)
        state.setEveningReminder(nil)
        state.setLastCall(3)
        state.setRemindLater(false)
        let again = TimeSinkApp.AppState(db: state.db)
        XCTAssertTrue(again.dailiesFolded)
        XCTAssertEqual(again.reminderSettings, ReminderSettings(enabled: false, eveningMinute: nil, lastCallHours: 3, remindLater: false))
        again.setEveningReminder(1320)
        XCTAssertEqual(DailySettings.text(state.db, "dailies.evening"), "22:00")
    }

    func testPermissionIsAskedForOnlyWhenSomethingIsTurnedOn() throws {
        let state = try makeState()
        var asked = 0
        state.onReminderWanted = { asked += 1 }
        state.refresh()
        state.saveDaily(appId: 1, DailySetup(enabled: false, resetMinute: 180))
        state.saveDaily(appId: 1, DailySetup(resetMinute: nil))
        state.setDailiesEnabled(false)
        state.setEveningReminder(nil)
        state.setLastCall(0)
        state.setRemindLater(false)
        XCTAssertEqual(asked, 0)
        state.saveDaily(appId: 1, DailySetup(resetMinute: 180))
        state.setDailiesEnabled(true)
        state.setEveningReminder(1260)
        state.setLastCall(1)
        state.setRemindLater(true)
        XCTAssertEqual(asked, 5)
    }

    func testNextReminderTile() throws {
        let state = try makeState()
        state.notificationAccess = .allowed
        XCTAssertEqual(state.nextReminderText, "None", "no game has a Daily")
        state.saveDaily(appId: 1, DailySetup(resetMinute: 180))
        XCTAssertEqual(state.nextReminderText, "None", "reminders are on, but the game was never opened")

        try state.db.exec("INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc) VALUES (1, 1700000000, 1700000100, 1700000100);")
        state.refresh()
        XCTAssertEqual(state.nextReminderText, Formatters.clock12(try XCTUnwrap(state.nextReminderUtc)))

        state.notificationAccess = .refused
        XCTAssertEqual(state.nextReminderText, "Off")
        state.notificationAccess = .allowed
        state.setLastCall(0)
        XCTAssertNotNil(state.nextReminderUtc, "the evening is still on")
        state.setEveningReminder(nil)
        XCTAssertEqual(state.nextReminderText, "Off")
        state.setLastCall(1)
        state.setDailiesEnabled(false)
        XCTAssertEqual(state.nextReminderText, "Off")
        XCTAssertEqual(state.dailies.count, 1, "still counted for the Games row in Settings")
    }

    func testANeverOpenedGameIsStillLeft() throws {
        let state = try makeState()
        state.saveDaily(appId: 1, DailySetup(resetMinute: 180))
        XCTAssertEqual(state.dailies.left.map(\.everOpened), [false])
        XCTAssertEqual(state.dailies.count, 1)
    }

    func testOnlyTheScreenReadsTheHistory() throws {
        let state = try makeState()
        state.saveDaily(appId: 1, DailySetup(resetMinute: 180))
        XCTAssertEqual(state.dailies.left[0].cells.count, 1)
        state.openDailies()
        XCTAssertEqual(state.dailies.left[0].cells.count, 7)
    }

    func testBackGoesFromAppSettingsToTheScreenToToday() throws {
        let state = try makeState()
        var closed = 0
        state.onClosePopover = { closed += 1 }
        state.saveDaily(appId: 1, DailySetup(resetMinute: 180))
        state.openDailies()
        state.dailiesEditingAppId = 1
        XCTAssertTrue(state.isDrilldownOrOverlay)
        state.saveDaily(appId: 1, DailySetup(resetMinute: 300))
        state.handleGoBack()
        XCTAssertNil(state.dailiesEditingAppId)
        XCTAssertTrue(state.showingDailies)
        XCTAssertEqual(state.dailies.left[0].resetMinute, 300, "the screen shows the new state on return")

        state.openReminderSettings()
        XCTAssertTrue(state.showingSettings)
        state.handleGoBack()
        XCTAssertFalse(state.showingSettings)
        XCTAssertTrue(state.showingDailies)
        state.handleGoBack()
        XCTAssertFalse(state.showingDailies)
        XCTAssertEqual(closed, 0)
        state.handleGoBack()
        XCTAssertEqual(closed, 1)
    }

    func testTabsAndTheOtherShortcutsLeaveTheScreen() throws {
        let state = try makeState()
        for leave in [{ state.switchToTab(.week) }, { state.cycleTab(forward: true) }, { state.toggleSettings() }, { state.showAddApp() }, { state.toggleKeyboardGuide() }, { state.resetToToday() }] {
            state.openDailies()
            state.dailiesEditingAppId = 1
            leave()
            XCTAssertFalse(state.showingDailies)
            XCTAssertNil(state.dailiesEditingAppId)
        }
    }

    func testOpeningTheScreenReplacesWhateverIsOpen() throws {
        let state = try makeState()
        state.selectedTab = .month
        state.showingSettings = true
        state.showingDevicesSync = true
        state.todayEditingAppId = 1
        state.selectedAppDetailId = 1
        state.openDailies()
        XCTAssertTrue(state.showingDailies)
        XCTAssertEqual(state.selectedTab, .today)
        state.handleGoBack()
        XCTAssertFalse(state.isDrilldownOrOverlay, "nothing else is left open under it")
    }

    func testEscapeInATimeFieldRestoresItAndClosesNothing() throws {
        let state = try makeState()
        state.openDailies()
        state.dailiesEditingAppId = 1
        var restored = 0
        state.restoreFocusedField = { restored += 1 }
        state.handleEscape()
        XCTAssertEqual(restored, 1)
        XCTAssertEqual(state.dailiesEditingAppId, 1)
    }

    func testTexts() {
        func daily(_ rule: DoneRule, playing: Bool, played: Int64, opened: Int64?) -> Daily {
            Daily(appId: 1, name: "a", rule: rule, done: false, playingNow: playing, playedSeconds: played, openedUtc: opened, deviceId: nil,
                  gameDayStartUtc: 0, nextResetUtc: 22680, resetMinute: 0, everOpened: true, changedUtc: 0, cells: [])
        }
        let resets = "resets \(Formatters.clock12(22680))"
        XCTAssertEqual(DailyText.left(daily(.open, playing: false, played: 0, opened: nil), 0), "Not opened yet · \(resets)")
        XCTAssertEqual(DailyText.left(daily(.play10, playing: true, played: 299, opened: 1), 0), "Playing now · 4 of 10 min")
        XCTAssertEqual(DailyText.left(daily(.play10, playing: false, played: 299, opened: 1), 0), "Played 4 of 10 min · \(resets)")
        XCTAssertEqual(DailyText.allDone(1), "1 daily done")
        XCTAssertEqual(DailyText.allDone(4), "All 4 dailies done")
        XCTAssertTrue(DailyText.isUrgent(3599, 0))
        XCTAssertFalse(DailyText.isUrgent(3600, 0))
        for map in [QuestMarker.left, QuestMarker.done] {
            XCTAssertEqual(map.count, 12)
            XCTAssertTrue(map.allSatisfy { $0.count == 12 })
        }
    }

    /// Local time on 30 Dec 2026, or another day of that month.
    private func local(_ hour: Int, _ minute: Int, day: Int = 30) -> Int64 {
        Int64(Calendar.current.date(from: DateComponents(year: 2026, month: 12, day: day, hour: hour, minute: minute))!.timeIntervalSince1970)
    }

    private func left(_ rule: DoneRule = .open, from start: Int64, to reset: Int64, playing: Bool = false, played: Int64 = 0, opened: Int64? = nil) -> Daily {
        Daily(appId: 1, name: "a", rule: rule, done: false, playingNow: playing, playedSeconds: played, openedUtc: opened, deviceId: nil,
              gameDayStartUtc: start, nextResetUtc: reset, resetMinute: 0, everOpened: true, changedUtc: 0, cells: [])
    }

    func testTheLastHourSaysSinceWhenAGameWasNotOpened() {
        let start = local(2, 0, day: 29), reset = local(2, 0)
        let twoAm = Formatters.clock12(reset)
        let yesterday = left(from: start, to: reset)
        XCTAssertEqual(DailyText.left(yesterday, reset - 6 * 3600), "Not opened yet · resets \(twoAm)")
        XCTAssertEqual(DailyText.left(yesterday, reset - 3600), "Not opened yet · resets \(twoAm)", "exactly an hour is not yet the last one")
        XCTAssertEqual(DailyText.left(yesterday, reset - 3599), "Not opened since \(twoAm) yesterday")
        XCTAssertEqual(DailyText.left(yesterday, reset - 1), "Not opened since \(twoAm) yesterday")
        XCTAssertEqual(DailyText.left(left(.play10, from: start, to: reset), reset - 60), "Not opened since \(twoAm) yesterday", "the Done rule does not matter")
    }

    /// A reset at 12:30 am: the last hour begins on the day the Game day began and ends on the next.
    func testYesterdayIsDecidedByTheLocalDate() {
        let start = local(0, 30), reset = local(0, 30, day: 31)
        let clock = Formatters.clock12(start), game = left(from: start, to: reset)
        XCTAssertEqual(DailyText.left(game, local(23, 45)), "Not opened since \(clock)")
        XCTAssertEqual(DailyText.left(game, local(23, 59)), "Not opened since \(clock)")
        XCTAssertEqual(DailyText.left(game, local(0, 0, day: 31)), "Not opened since \(clock) yesterday")
    }

    func testAPlay10GameThatWasOpenedKeepsItsLineInTheLastHour() {
        let start = local(2, 0, day: 29), reset = local(2, 0), now = reset - 600
        XCTAssertEqual(DailyText.left(left(.play10, from: start, to: reset, playing: true, played: 299, opened: now - 299), now), "Playing now · 4 of 10 min")
        XCTAssertEqual(DailyText.left(left(.play10, from: start, to: reset, played: 299, opened: now - 900), now), "Played 4 of 10 min · resets \(Formatters.clock12(reset))")
    }

    func testTheSetupCardNamesASingleGame() {
        let one = [GameToSetUp(appId: 1, name: "Blue Archive")], two = one + [GameToSetUp(appId: 2, name: "Honkai: Star Rail")]
        XCTAssertEqual(DailyText.setupTitle(one), "Track dailies for Blue Archive?")
        XCTAssertEqual(DailyText.setupHint(one), "Enter when it resets, in your own time.")
        XCTAssertEqual(DailyText.setupTitle(two), "Track dailies for 2 gacha games?")
        XCTAssertEqual(DailyText.setupHint(two), "Enter when each one resets, in your own time. Leave one blank to skip it.")
    }
}

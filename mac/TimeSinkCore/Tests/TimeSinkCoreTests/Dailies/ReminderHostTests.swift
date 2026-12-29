import XCTest
@testable import TimeSinkApp
@testable import TimeSinkCore

/// What the app adds around the reminder check: when it may run, and what surrounds the result.
final class ReminderHostTests: XCTestCase {
    private let now = Date(timeIntervalSince1970: 1_800_000_000)
    private func at(_ seconds: TimeInterval) -> Date { now.addingTimeInterval(seconds) }

    func testAfterWakingTheCheckWaitsForSync() {
        var gate = ReminderGate()
        XCTAssertTrue(gate.isOpen(now: now, displayOn: true, syncs: true), "nothing to wait for")
        XCTAssertEqual(gate.woke(now: now, syncs: true), 30)
        XCTAssertFalse(gate.isOpen(now: at(29), displayOn: true, syncs: true))
        XCTAssertTrue(gate.isOpen(now: at(30), displayOn: true, syncs: true))
        XCTAssertEqual(gate.woke(now: now, syncs: false), 5)
        XCTAssertTrue(gate.isOpen(now: at(5), displayOn: true, syncs: false))
    }

    func testNothingIsShownWhileTheMacSleeps() {
        var gate = ReminderGate()
        gate.slept()
        for hour in 1...8 { XCTAssertFalse(gate.isOpen(now: at(Double(hour) * 3600), displayOn: false, syncs: true)) }
        gate.woke(now: at(9 * 3600), syncs: true)
        XCTAssertTrue(gate.isOpen(now: at(9 * 3600 + 30), displayOn: true, syncs: true))
    }

    func testACancelledSleepDoesNotSilenceRemindersForGood() {
        var gate = ReminderGate()
        gate.slept()
        XCTAssertFalse(gate.isOpen(now: at(60), displayOn: true, syncs: true))
        XCTAssertTrue(gate.isOpen(now: at(90), displayOn: true, syncs: true))
    }

    func testAClockSetBackDoesNotKeepTheGateShut() {
        var gate = ReminderGate()
        gate.woke(now: now, syncs: true)
        XCTAssertTrue(gate.isOpen(now: at(-7200), displayOn: true, syncs: true))
    }

    @MainActor
    func testTooltip() {
        XCTAssertEqual(StatusBarController.tooltip(nil), "TimeSink")
        XCTAssertEqual(StatusBarController.tooltip("2 dailies left, next reset 2:00 am"), "TimeSink\n2 dailies left, next reset 2:00 am")
    }

    /// As under `swift run`: no bundle, so no notification center, and nothing may touch it.
    @MainActor
    func testWithoutABundleTheNotifierDoesNothing() {
        let notifier = DailiesNotifier()
        notifier.readAccess()
        notifier.ask()
        notifier.show(DailyNotice(title: "a", body: "b"))
        XCTAssertEqual(notifier.access, .unavailable)
    }

    /// The text a Mac notification has: the shared rules with the app's own 12 hour clock.
    func testTheAppsClockInTheText() throws {
        let doc = try DailiesFixtureTests.document()
        let c = try XCTUnwrap(doc.reminderCases.first { $0.name == "evening-several" })
        let db = try DailiesFixtureTests.seed(doc, apps: c.apps, dailies: c.dailies, sessions: c.sessions)
        let clock = { (utc: Int64) in ResetTime.format(Int(utc % 86400 / 60)) }
        let check = try DailyReminders(db: db, zone: TimeZone(secondsFromGMT: 0)!, clock: clock).check(now: DailiesFixtureTests.date("2026-12-30T21:00:00Z"))
        XCTAssertEqual(check.notice, DailyNotice(title: "2 dailies left", body: "Resets: Blue Archive 2:00 am, Honkai: Star Rail 3:00 am."))
        XCTAssertEqual(check.status, "2 dailies left, next reset 2:00 am")
    }
}

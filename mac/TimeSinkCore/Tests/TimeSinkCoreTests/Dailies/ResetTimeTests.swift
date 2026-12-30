import XCTest
@testable import TimeSinkCore

final class ResetTimeTests: XCTestCase {
    func testBothClocksAreRead() {
        let accepted: [(String, Int)] = [
            ("3:00", 180), ("03:00", 180), (" 3:00 am ", 180), ("3:00AM", 180), ("3:00 pm", 900), ("12:00 am", 0),
            ("12:30 pm", 750), ("15:30", 930), ("0:00", 0), ("23:59", 1439),
        ]
        for (text, minute) in accepted { XCTAssertEqual(ResetTime.parse(text), minute, text) }
    }

    func testAnythingElseIsRefused() {
        for text in ["", "3", "abc", "25:00", "24:00", "3:60", "3:0", "003:00", "13:00 pm", "0:30 am", "-3:00", "3:00 xm", "03:00:00", "am", "٣:٠٠"] {
            XCTAssertNil(ResetTime.parse(text), text)
        }
    }

    func testEveryTimeReadsBack() {
        XCTAssertEqual(ResetTime.format(180), "3:00 am")
        XCTAssertEqual(ResetTime.format(0), "12:00 am")
        XCTAssertEqual(ResetTime.format(750), "12:30 pm")
        for minute in 0..<1440 { XCTAssertEqual(ResetTime.parse(ResetTime.format(minute)), minute) }
    }

    func testAnHourUpOrDownGoesRoundTheClockAndKeepsTheMinutes() {
        XCTAssertEqual(ResetTime.shift(30, hours: -1), 1410)
        XCTAssertEqual(ResetTime.shift(1410, hours: 1), 30)
        XCTAssertEqual(ResetTime.shift(185, hours: 1), 245)
        XCTAssertEqual(ResetTime.shift(0, hours: -1), 1380)
    }

    func testTheTimeLeftIsRoundedUpToWholeMinutes() {
        let expected: [(Int64, String)] = [(-5, "0m"), (0, "0m"), (1, "1m"), (60, "1m"), (3599, "1h 00m"), (22680, "6h 18m"), (22666, "6h 18m")]
        for (seconds, text) in expected { XCTAssertEqual(ResetTime.countdown(seconds), text, "\(seconds)") }
    }

    func testTheTimerCountsToTheSecond() {
        let expected: [(Int64, String)] = [(22685, "06:18:05"), (59, "00:00:59"), (86400, "24:00:00"), (0, "00:00:00"), (-5, "00:00:00")]
        for (seconds, text) in expected { XCTAssertEqual(ResetTime.timer(seconds), text, "\(seconds)") }
    }

    func testTheNextResetIsLaterTodayOrTomorrowAndNeverNow() {
        let utc = TimeZone(secondsFromGMT: 0)!
        let noon: Int64 = 1_798_632_000 // 2026-12-30 12:00 UTC
        XCTAssertEqual(noon % 86400, 43200)
        XCTAssertEqual(ResetTime.next(13 * 60, nowUtc: noon, zone: utc), noon + 3600)
        XCTAssertEqual(ResetTime.next(12 * 60, nowUtc: noon, zone: utc), noon + 86400)
        XCTAssertEqual(ResetTime.next(11 * 60, nowUtc: noon, zone: utc), noon + 23 * 3600)
    }

    /// Reset at 02:30, 01:30 and midnight around every clock change of a year, in zones that change by an hour, by half an hour and at midnight.
    func testGameDaysAlwaysMeetAndHoldNow() {
        for id in ["America/New_York", "Europe/Berlin", "Australia/Lord_Howe", "America/Santiago", "Asia/Jakarta", "Pacific/Apia"] {
            let zone = TimeZone(identifier: id)!
            for minute in [0, 90, 150, 1439] {
                for start in stride(from: Int64(1_767_225_600), to: 1_798_761_600, by: 86400 * 3 + 5000) {
                    let days = GameDays.last(3, nowUtc: start, resetMinute: minute, zone: zone)
                    XCTAssertEqual(days.count, 3)
                    XCTAssertTrue(days[2].start <= start && start < days[2].end, "\(id) \(minute) \(start)")
                    XCTAssertEqual(days[0].end, days[1].start)
                    XCTAssertEqual(days[1].end, days[2].start)
                    for d in days { XCTAssertTrue((82800...90000).contains(d.end - d.start), "\(id) \(minute): \(d.end - d.start)") }
                }
            }
        }
    }
}

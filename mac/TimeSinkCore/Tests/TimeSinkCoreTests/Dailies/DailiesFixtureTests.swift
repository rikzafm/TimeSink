import XCTest
import Foundation
@testable import TimeSinkCore

/// Runs every case of `shared/fixtures/dailies.json` against a real database (the format is in the fixtures README, section 4).
final class DailiesFixtureTests: XCTestCase {
    func testEveryCasePasses() throws {
        let doc = try Self.document()
        XCTAssertEqual(doc.cases.count, try Self.rawCount("cases"))
        var ran = 0
        for c in doc.cases {
            try XCTContext.runActivity(named: c.name) { _ in
                let zone = try XCTUnwrap(TimeZone(identifier: c.timeZoneId ?? doc.timeZoneId), c.name)
                let db = try Self.seed(doc, apps: c.apps, dailies: c.dailies, sessions: c.sessions)

                let result = try DailiesQuery.run(db: db, now: Self.date(c.now), zone: zone)

                XCTAssertEqual(result.nextResetUtc, try c.expected.nextReset.map(Self.utc), "\(c.name): nextReset")
                XCTAssertTrue(result.left.allSatisfy { !$0.done } && result.done.allSatisfy(\.done), c.name)
                XCTAssertEqual(result.left.map(Row.init), try c.expected.left.map(Row.init), "\(c.name): left")
                XCTAssertEqual(result.done.map(Row.init), try c.expected.done.map(Row.init), "\(c.name): done")

                // The card and the reminder check ask for the current Game day alone: all but the history must come out the same.
                let brief = try DailiesQuery.run(db: db, now: Self.date(c.now), zone: zone, days: 1)
                XCTAssertEqual(brief.all.map { Row($0, history: false) }, result.all.map { Row($0, history: false) }, "\(c.name): days 1")
                XCTAssertEqual(brief.all.map(\.everOpened), result.all.map(\.everOpened), "\(c.name): ever opened")
                XCTAssertEqual(brief.all.map(\.changedUtc), result.all.map(\.changedUtc), "\(c.name): changed")
                XCTAssertEqual(brief.all.map(\.cells), result.all.map { [$0.cells.last!] }, "\(c.name): current cell")
            }
            ran += 1
        }
        print("dailies.json: ran \(ran) cases")
        XCTAssertGreaterThanOrEqual(ran, 33)
    }

    func testEveryReminderCasePasses() throws {
        let doc = try Self.document()
        XCTAssertEqual(doc.reminderCases.count, try Self.rawCount("reminderCases"))
        var ran = 0, checks = 0
        for c in doc.reminderCases {
            try XCTContext.runActivity(named: c.name) { _ in
                let zone = try XCTUnwrap(TimeZone(identifier: c.timeZoneId ?? doc.timeZoneId), c.name)
                let db = try Self.seed(doc, apps: c.apps, dailies: c.dailies, sessions: c.sessions)
                DailySettings.set(db, "dailies.enabled", c.settings.enabled ? "true" : "false")
                DailySettings.set(db, "dailies.evening", c.settings.evening)
                DailySettings.set(db, "dailies.lastCall", String(c.settings.lastCall))
                DailySettings.set(db, "dailies.remindLater", c.settings.remindLater ? "true" : "false")
                let clock = DateFormatter()
                clock.locale = Locale(identifier: "en_US_POSIX")
                clock.timeZone = zone
                clock.dateFormat = "HH:mm"

                for step in c.checks {
                    let now = try Self.date(step.now)
                    let at = "\(c.name) at \(step.now)"
                    // A new object each time, as after a restart: only the database remembers.
                    let check = try DailyReminders(db: db, zone: zone) { clock.string(from: Date(timeIntervalSince1970: TimeInterval($0))) }.check(now: now)
                    XCTAssertEqual(check.notice, step.notice.map { DailyNotice(title: $0.title, body: $0.body) }, at)
                    XCTAssertEqual(check.status, step.status, at)
                    let next = DailyReminders.next(try DailiesQuery.run(db: db, now: now, zone: zone), settings: ReminderSettings(db: db), now: now, zone: zone)
                    XCTAssertEqual(next, try step.next.map(Self.utc), "\(at): next")
                    checks += 1
                }
            }
            ran += 1
        }
        print("dailies.json: ran \(ran) reminder cases, \(checks) checks")
        XCTAssertGreaterThanOrEqual(ran, 30)
    }

    /// A field this runner does not know would otherwise go unchecked.
    func testTheRunnerKnowsEveryFieldInTheFile() throws {
        let known: [String: Set<String>] = [
            "document": ["name", "description", "timeZoneId", "devices", "cases", "reminderCases"],
            "case": ["name", "description", "timeZoneId", "now", "apps", "dailies", "sessions", "expected", "settings", "checks"],
            "devices": ["id", "name", "platform", "isLocal"],
            "apps": ["id", "name", "device", "kind", "mainId", "added", "retired"],
            "dailies": ["app", "enabled", "resetMinute", "rule", "updatedUtc"],
            "sessions": ["app", "start", "end"],
            "expected": ["nextReset", "left", "done"],
            "daily": ["app", "name", "playing", "playedSeconds", "openedAt", "device", "gameDayStart", "nextReset", "cells"],
            "settings": ["enabled", "evening", "lastCall", "remindLater"],
            "checks": ["now", "notice", "status", "next"],
            "notice": ["title", "body"],
        ]
        func check(_ value: Any?, _ kind: String) {
            for object in (value as? [[String: Any]]) ?? [(value as? [String: Any]) ?? [:]] {
                XCTAssertEqual(Set(object.keys).subtracting(known[kind]!), [], "unknown \(kind) field")
            }
        }
        let root = try Self.raw()
        check(root, "document")
        check(root["devices"], "devices")
        for list in ["cases", "reminderCases"] {
            for c in root[list] as! [[String: Any]] {
                check(c, "case")
                for part in ["apps", "dailies", "sessions", "settings", "checks", "expected"] { check(c[part], part) }
                for d in ["left", "done"] { check((c["expected"] as? [String: Any])?[d], "daily") }
                for step in c["checks"] as? [[String: Any]] ?? [] { check(step["notice"], "notice") }
            }
        }
    }

    // MARK: - Seeding

    static func seed(_ doc: Document, apps: [App], dailies: [Stored], sessions: [Session]) throws -> SQLiteDatabase {
        let db = try SQLiteDatabase.inMemory()
        try Migrator.apply(to: db)
        func run(_ sql: String, _ values: [Any?]) throws {
            let stmt = try db.prepare(sql)
            for (i, v) in values.enumerated() {
                switch v {
                case let t as String: try stmt.bind(text: t, at: Int32(i + 1))
                case let n as Int64: try stmt.bind(int64: n, at: Int32(i + 1))
                case let n as Int: try stmt.bind(int64: Int64(n), at: Int32(i + 1))
                default: try stmt.bindNull(at: Int32(i + 1))
                }
            }
            _ = try stmt.step()
        }

        let local = try XCTUnwrap(doc.devices.first { $0.isLocal }).id
        try db.exec("DELETE FROM devices;")
        for d in doc.devices {
            try run("INSERT INTO devices (device_id, name, platform, is_local, first_seen_utc) VALUES (?1, ?2, ?3, ?4, '');", [d.id, d.name, d.platform, d.isLocal ? 1 : 0])
        }
        try run("UPDATE settings SET value = ?1 WHERE key = 'device.id';", [local])
        for a in apps {
            let kind = try XCTUnwrap(AppKind.allCases.first { "\($0)".caseInsensitiveCompare(a.kind ?? "Gacha") == .orderedSame }, "kind \(a.kind ?? "")")
            try run("INSERT INTO apps (id, exe_path, display_name, added_utc, device_id, kind, state) VALUES (?1, ?2, ?3, ?4, ?5, ?6, ?7);",
                    [a.id, "c:\\games\\\(a.id).exe", a.name, try utc(a.added ?? "2026-01-01T00:00:00Z"), a.device ?? local, kind.rawValue, a.retired == true ? "retired" : "tracked"])
        }
        for a in apps where a.mainId != nil { try run("UPDATE apps SET canonical_id = ?1 WHERE id = ?2;", [a.mainId, a.id]) }
        for d in dailies {
            try run("INSERT INTO app_dailies (app_id, enabled, reset_minute, done_rule, updated_utc) VALUES (?1, ?2, ?3, ?4, ?5);",
                    [d.app, d.enabled ?? true ? 1 : 0, d.resetMinute, d.rule ?? "open", d.updatedUtc ?? 1])
        }
        for s in sessions {
            try run("INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc) VALUES (?1, ?2, ?3, ?4);", [s.app, try utc(s.start), try s.end.map(utc), try utc(s.end ?? s.start)])
        }
        return db
    }

    // MARK: - The file

    private static func data() throws -> Data {
        try Data(contentsOf: try XCTUnwrap(FixtureLoaderTests.findFixturesDirectory()).appendingPathComponent("dailies.json"))
    }

    private static func raw() throws -> [String: Any] {
        try XCTUnwrap(JSONSerialization.jsonObject(with: data()) as? [String: Any])
    }

    private static func rawCount(_ list: String) throws -> Int { try XCTUnwrap(raw()[list] as? [Any]).count }

    static func document() throws -> Document { try JSONDecoder().decode(Document.self, from: data()) }

    static func date(_ text: String) throws -> Date { try XCTUnwrap(ISO8601DateFormatter().date(from: text), text) }
    static func utc(_ text: String) throws -> Int64 { Int64(try date(text).timeIntervalSince1970) }

    struct Row: Equatable {
        let app: Int64, name: String, playing: Bool, played: Int64, opened: Int64?, device: String?, start: Int64, next: Int64, cells: String

        init(_ d: Daily) { self.init(d, history: true) }

        init(_ d: Daily, history: Bool) {
            app = d.appId; name = d.name; playing = d.playingNow; played = d.playedSeconds; opened = d.openedUtc; device = d.deviceId
            start = d.gameDayStartUtc; next = d.nextResetUtc; cells = history ? d.cells.map(\.rawValue).joined(separator: " ") : ""
        }

        init(_ d: ExpectedDaily) throws {
            app = d.app; name = d.name; playing = d.playing; played = d.playedSeconds; opened = try d.openedAt.map(utc); device = d.device
            start = try utc(d.gameDayStart); next = try utc(d.nextReset); cells = d.cells.joined(separator: " ")
        }
    }

    struct Document: Decodable {
        let timeZoneId: String, devices: [Device], cases: [Case], reminderCases: [ReminderCase]
    }
    struct Device: Decodable { let id: String, name: String, platform: String, isLocal: Bool }
    struct App: Decodable { let id: Int64, name: String, device: String?, kind: String?, mainId: Int64?, added: String?, retired: Bool? }
    struct Stored: Decodable { let app: Int64, enabled: Bool?, resetMinute: Int?, rule: String?, updatedUtc: Int64? }
    struct Session: Decodable { let app: Int64, start: String, end: String? }
    struct Case: Decodable {
        let name: String, timeZoneId: String?, now: String, apps: [App], dailies: [Stored], sessions: [Session], expected: Expected
    }
    struct Expected: Decodable { let nextReset: String?, left: [ExpectedDaily], done: [ExpectedDaily] }
    struct ExpectedDaily: Decodable {
        let app: Int64, name: String, playing: Bool, playedSeconds: Int64, openedAt: String?, device: String?, gameDayStart: String, nextReset: String, cells: [String]
    }
    struct ReminderCase: Decodable {
        let name: String, timeZoneId: String?, apps: [App], dailies: [Stored], sessions: [Session], settings: Settings, checks: [Check]
    }
    struct Settings: Decodable { let enabled: Bool, evening: String, lastCall: Int, remindLater: Bool }
    struct Check: Decodable { let now: String, notice: Notice?, status: String?, next: String? }
    struct Notice: Decodable { let title: String, body: String }
}

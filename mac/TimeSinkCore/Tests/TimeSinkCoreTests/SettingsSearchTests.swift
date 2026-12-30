import XCTest
@testable import TimeSinkCore

final class SettingsSearchTests: XCTestCase {
    private let rows = SettingsRow.all(otherDevice: true)

    private func find(_ query: String) -> [SettingsRowID] {
        let found = SettingsSearch.match(query, in: rows)
        return rows.map(\.id).filter(found.contains)
    }

    private func rows(_ texts: [SettingsRowID: String]) -> [SettingsRow] {
        texts.map { SettingsRow(id: $0.key, section: .about, label: $0.value) }
    }

    func testEveryRowIsInTheListOnceWithItsTexts() {
        XCTAssertEqual(rows.map(\.id), SettingsRowID.allCases)
        XCTAssertEqual(Set(rows.map(\.label)).count, rows.count)
        XCTAssertTrue(rows.allSatisfy { !$0.label.isEmpty && !$0.keywords.isEmpty })
        // Sections in page order, each in one piece.
        XCTAssertEqual(rows.map(\.section).reduce(into: [SettingsSectionID]()) { if $0.last != $1 { $0.append($1) } }, SettingsSectionID.allCases)
    }

    func testABlankQueryFindsEverything() {
        for query in ["", "   ", "?!"] { XCTAssertEqual(find(query).count, rows.count, query) }
    }

    func testAWordHitsAtItsStartAndFromThreeLettersAnywhere() {
        let some = rows([.theme: "Backup now", .accent: "Other"])
        XCTAssertEqual(SettingsSearch.match("b", in: some), [.theme])
        XCTAssertEqual(SettingsSearch.match("ba", in: some), [.theme])
        XCTAssertEqual(SettingsSearch.match("up", in: some), [], "two letters only at the start of a word")
        XCTAssertEqual(SettingsSearch.match("kup", in: some), [.theme])
        XCTAssertEqual(SettingsSearch.match("her", in: some), [.accent])
    }

    func testEveryWordMustHitTheSameRowInAnyOrder() {
        XCTAssertEqual(find("backup restore"), [.restore])
        XCTAssertEqual(find("restore backup"), [.restore])
        XCTAssertEqual(find("theme backup"), [])
    }

    func testCaseAccentsAndPunctuationDoNotMatter() {
        XCTAssertEqual(find("THÈME"), [.theme])
        XCTAssertEqual(find("  theme, "), [.theme])
        XCTAssertEqual(find("json/csv"), [.export])
        XCTAssertEqual(find("today's total"), [.menuBarTime])
    }

    func testLabelDescriptionSectionOptionsAndKeywordsAllCount() {
        XCTAssertEqual(find("evening"), [.eveningReminder])
        XCTAssertEqual(find("quietly"), [.openAtLogin])
        XCTAssertEqual(find("appearance"), [.theme, .accent, .menuBarTime, .todayLayout, .header, .appIcon])
        XCTAssertEqual(find("pink"), [.accent])
        XCTAssertEqual(find("11:00 pm"), [.eveningReminder])
        XCTAssertEqual(find("weekly"), [.automaticBackup])
        XCTAssertEqual(find("dropbox"), [.sync])
    }

    func testHiddenKeywords() {
        let expected: [(String, SettingsRowID)] = [
            ("autostart", .openAtLogin), ("boot", .openAtLogin), ("sunday", .weekStart), ("calendar", .weekStart), ("minimum", .minSession), ("seconds", .minSession),
            ("missed", .remindOnWake), ("late", .remindOnWake), ("hours", .lastCall), ("play 10 minutes", .dailiesGames), ("done rule", .dailiesGames),
            ("dark mode", .theme), ("colour", .accent), ("color", .theme), ("logo", .appIcon), ("dock", .appIcon), ("onedrive", .sync), ("passphrase", .sync), ("windows computer", .sync),
            ("rename", .deviceName), ("schedule", .automaticBackup), ("save copy", .backUpNow), ("recover", .restore), ("import", .restore), ("download", .export),
            ("erase", .deleteHistory), ("wipe", .deleteHistory), ("version", .about),
        ]
        for (query, id) in expected { XCTAssertTrue(find(query).contains(id), query) }
        XCTAssertEqual(find("notification"), [.dailiesEnabled, .eveningReminder, .lastCall, .remindOnWake])
    }

    func testTheOtherComputerIsFoundOnlyWhenOneIsSynced() {
        XCTAssertTrue(find("shared").contains(.dailiesGames))
        XCTAssertFalse(SettingsSearch.match("shared", in: SettingsRow.all(otherDevice: false)).contains(.dailiesGames))
    }

    func testMisspellingsAreTriedOnlyWhenNothingMatches() {
        XCTAssertEqual(find("acent"), [.accent])
        XCTAssertEqual(find("bakcup"), [.automaticBackup, .backUpNow, .restore, .export, .deleteHistory], "swapped letters are one edit; the section title has it too")
        XCTAssertEqual(find("evning remindr"), [.eveningReminder])
        let some = rows([.theme: "Sync", .accent: "Sink"])
        XCTAssertEqual(SettingsSearch.match("sync", in: some), [.theme], "a real hit keeps the near ones out")
        XCTAssertEqual(SettingsSearch.match("synk", in: some), [.theme, .accent])
    }

    /// "the" is one edit from "thme" too, but too short to be compared.
    func testAShortWordOfTheRowIsNotAMisspelling() {
        let found = find("thme")
        XCTAssertTrue(found.contains(.theme))
        for id in [SettingsRowID.openAtLogin, .pauseWhileSleep] {
            XCTAssertTrue("\(SettingsRow.of(id, otherDevice: true))".contains(" the "))
            XCTAssertFalse(found.contains(id), "\(id)")
        }
        XCTAssertEqual(SettingsSearch.match("thme", in: rows([.theme: "Theme", .accent: "The", .sync: "All of the rest"])), [.theme])
    }

    func testHowFarAMisspellingMayGo() {
        let some = rows([.theme: "encryption"])
        XCTAssertEqual(SettingsSearch.match("enx", in: some), [], "three letters are not guessed")
        XCTAssertEqual(SettingsSearch.match("encx", in: some), [.theme], "against the beginning of the word")
        XCTAssertEqual(SettingsSearch.match("enxx", in: some), [])
        XCTAssertEqual(SettingsSearch.match("encrxxt", in: some), [], "seven letters: one edit")
        XCTAssertEqual(SettingsSearch.match("encrxxti", in: some), [.theme], "eight letters: two")
        XCTAssertEqual(SettingsSearch.match("encxxxti", in: some), [])
    }

    func testNothing() {
        XCTAssertEqual(find("zebra"), [])
    }
}

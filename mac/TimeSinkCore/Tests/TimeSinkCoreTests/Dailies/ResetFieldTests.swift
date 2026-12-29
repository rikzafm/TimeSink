import XCTest
import SwiftUI
import AppKit
@testable import TimeSinkApp
@testable import TimeSinkCore

/// The reset time field of App settings, typed into through its real text editor.
@MainActor
final class ResetFieldTests: XCTestCase {
    private var state: TimeSinkApp.AppState!
    private var window: NSWindow!

    override func setUp() async throws {
        let db = try SQLiteDatabase.inMemory()
        try Migrator.apply(to: db)
        try db.exec("INSERT INTO apps (id, exe_path, display_name, added_utc, device_id, kind) SELECT 1, '/g.app', 'Game', 1700000000, value, 2 FROM settings WHERE key = 'device.id';")
        state = TimeSinkApp.AppState(db: db)
        state.saveDaily(appId: 1, DailySetup(resetMinute: 180, rule: .play10))
        state.openDailies()
        state.dailiesEditingAppId = 1
        window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 400, height: 640), styleMask: [.titled], backing: .buffered, defer: false)
        window.isReleasedWhenClosed = false
        window.contentView = NSHostingView(rootView: PopoverRootView(state: state))
        settle()
    }

    override func tearDown() async throws {
        window.contentView = nil
        window.close()
    }

    private func settle() {
        window.contentView?.layoutSubtreeIfNeeded()
        RunLoop.main.run(until: Date().addingTimeInterval(0.1))
    }

    private var field: NSTextField? {
        func find(_ v: NSView) -> [NSTextField] { (v as? NSTextField).map { [$0] } ?? v.subviews.flatMap(find) }
        return find(window.contentView!).first { $0.isEditable && $0.stringValue != "Game" }
    }

    private func type(_ text: String) throws {
        let field = try XCTUnwrap(field)
        XCTAssertTrue(window.makeFirstResponder(field))
        settle()
        let editor = try XCTUnwrap(field.currentEditor() as? NSTextView)
        editor.selectAll(nil)
        editor.insertText(text, replacementRange: editor.selectedRange())
        settle()
    }

    private var stored: Int? { state.dailySetup(appId: 1)?.resetMinute }

    func testAValidTimeIsSavedOnEnterAndRedrawn() throws {
        XCTAssertEqual(field?.stringValue, "3:00 am")
        try type("15:30")
        XCTAssertEqual(stored, 180, "not while typing")
        (field?.currentEditor() as? NSTextView)?.insertNewline(nil)
        settle()
        XCTAssertEqual(stored, 930)
        XCTAssertEqual(field?.stringValue, "3:30 pm")
        XCTAssertEqual(state.dailySetup(appId: 1)?.rule, .play10, "the rest is kept")
    }

    func testAValidTimeIsSavedWhenTheFocusLeavesOrTheScreenCloses() throws {
        try type("5:00")
        window.makeFirstResponder(nil)
        settle()
        XCTAssertEqual(stored, 300)
        try type("6:00")
        state.handleGoBack()
        settle()
        XCTAssertNil(state.dailiesEditingAppId)
        XCTAssertEqual(stored, 360)
    }

    func testAnInvalidTimeIsNeverSavedAndStaysInTheField() throws {
        try type("25:00")
        window.makeFirstResponder(nil)
        settle()
        XCTAssertEqual(stored, 180)
        XCTAssertEqual(field?.stringValue, "25:00")
    }

    func testEscapeRestoresTheStoredTimeWithoutClosingTheScreen() throws {
        for text in ["abc", "7:00"] {
            try type(text)
            state.handleEscape()
            settle()
            XCTAssertEqual(field?.stringValue, "3:00 am")
            XCTAssertEqual(stored, 180)
            XCTAssertEqual(state.dailiesEditingAppId, 1)
        }
        XCTAssertNil(state.restoreFocusedField)
        state.handleEscape()
        XCTAssertNil(state.dailiesEditingAppId, "the next one goes back")
    }

    func testAClearedFieldShowsTheStoredTimeAgain() throws {
        try type("")
        window.makeFirstResponder(nil)
        settle()
        XCTAssertEqual(field?.stringValue, "3:00 am")
        XCTAssertEqual(stored, 180)
    }

    func testAnotherTypeRemovesTheSectionAndGachaBringsTheSameValuesBack() throws {
        let lib = MacAppLibrary(db: state.db)
        for (kind, shown) in [(AppKind.game, false), (.gacha, true)] {
            try lib.updateApp(appId: 1, displayName: "Game", kind: kind, isBackground: false)
            state.dailiesEditingAppId = nil
            settle()
            state.dailiesEditingAppId = 1
            settle()
            XCTAssertEqual(field != nil, shown)
        }
        XCTAssertEqual(field?.stringValue, "3:00 am")
    }

    func testATimeSyncedInWhileTheScreenIsOpenIsShownAndKept() throws {
        try DailyStore.save(db: state.db, appId: 1, setup: DailySetup(resetMinute: 600), nowUtc: 4_000_000_000)
        state.refresh()
        settle()
        XCTAssertEqual(field?.stringValue, "10:00 am")
    }
}

import XCTest
import SwiftUI
import AppKit
@testable import TimeSinkApp
@testable import TimeSinkCore

/// The Settings page under its search box: what it shows, and how keys and navigation treat the text.
@MainActor
final class SettingsPageTests: XCTestCase {
    private var state: TimeSinkApp.AppState!
    private var window: NSWindow!

    override func setUp() async throws {
        _ = NSApplication.shared // Escape asks it for the key window; without it these tests only passed after others had made it
        let db = try SQLiteDatabase.inMemory()
        try Migrator.apply(to: db)
        state = TimeSinkApp.AppState(db: db)
    }

    override func tearDown() async throws {
        window?.contentView = nil
        window?.close()
        window = nil
    }

    private func shown(_ query: String) -> [SettingsView.PageSection] {
        SettingsView.visible(SettingsView(state: state).page, query: query, otherDevice: false)
    }

    // MARK: - Rows and sections

    /// `PageRow` needs an id, so a row that is not in the list cannot be put on the page; this is the other direction, and the order.
    func testThePageIsTheListInItsOrder() {
        for access in [NotificationAccess.unavailable, .refused, .notAsked, .allowed] {
            state.notificationAccess = access
            let page = SettingsView(state: state).page
            XCTAssertEqual(page.map(\.id), SettingsSectionID.allCases)
            XCTAssertEqual(page.flatMap { s in s.rows.map { "\(s.id) \($0.id)" } }, SettingsRow.all(otherDevice: false).map { "\($0.section) \($0.id)" })
        }
    }

    func testABlankQueryShowsThePageAsItIs() {
        XCTAssertEqual(shown("").map(\.id), SettingsSectionID.allCases)
        XCTAssertEqual(shown(" ").flatMap(\.rows).count, SettingsRowID.allCases.count)
    }

    func testOnlyMatchingRowsAndTheirSectionsShowInPageOrder() {
        let color = shown("color")
        XCTAssertEqual(color.map(\.id), [.appearance])
        XCTAssertEqual(color[0].rows.map(\.id), [.theme, .accent])
        let off = shown("off")
        XCTAssertEqual(off.map(\.id), [.dailies, .backup])
        XCTAssertEqual(off.flatMap(\.rows).map(\.id), [.eveningReminder, .lastCall, .automaticBackup])
        XCTAssertTrue(shown("zebra").isEmpty)
    }

    // MARK: - Opening, closing, Escape

    func testTheQueryIsEmptyEachTimeSettingsIsOpened() {
        state.showingSettings = true
        state.settingsQuery = "theme"
        state.showingAppIconPicker = true
        state.handleGoBack()
        XCTAssertEqual(state.settingsQuery, "theme", "kept while a sub-screen was open")
        state.handleGoBack()
        XCTAssertFalse(state.showingSettings)
        state.showingSettings = true
        XCTAssertEqual(state.settingsQuery, "")
        for leave in [{ self.state.toggleSettings() }, { self.state.switchToTab(.week) }, { self.state.resetToToday() }, { self.state.openDailies() }] {
            state.showingSettings = true
            state.settingsQuery = "theme"
            leave()
            state.showingSettings = true
            XCTAssertEqual(state.settingsQuery, "")
        }
    }

    func testRemindersOnTheDailiesScreenOpensAnUnfilteredPage() {
        state.openDailies()
        state.settingsQuery = "theme"
        state.openReminderSettings()
        XCTAssertEqual(state.settingsQuery, "")
        XCTAssertTrue(state.settingsScrollToDailies)
        state.settingsQuery = "theme"
        state.openReminderSettings()
        XCTAssertEqual(state.settingsQuery, "", "also when Settings was open already")
    }

    func testEscapeClearsThenLeavesTheFieldThenCloses() {
        state.showingSettings = true
        state.settingsQuery = "theme"
        state.settingsSearchFocused = true
        state.handleEscape()
        XCTAssertEqual(state.settingsQuery, "")
        XCTAssertTrue(state.settingsSearchFocused)
        XCTAssertTrue(state.showingSettings)
        state.handleEscape()
        XCTAssertFalse(state.settingsSearchFocused)
        XCTAssertTrue(state.showingSettings)
        state.handleEscape()
        XCTAssertFalse(state.showingSettings)
    }

    func testEscapeOnASubScreenLeavesTheQueryAlone() {
        state.showingSettings = true
        state.settingsQuery = "keyboard"
        state.showingKeyboardGuide = true
        state.handleEscape()
        XCTAssertFalse(state.showingKeyboardGuide)
        XCTAssertEqual(state.settingsQuery, "keyboard")
    }

    func testCmdFWorksOnlyOnThePageItself() {
        state.searchSettings()
        XCTAssertEqual(state.settingsSearchRequests, 0, "Settings is closed")
        state.showingSettings = true
        state.searchSettings()
        XCTAssertEqual(state.settingsSearchRequests, 1)
        let covers: [ReferenceWritableKeyPath<TimeSinkApp.AppState, Bool>] = [
            \.showingDevicesSync, \.showingAppIconPicker, \.showingKeyboardGuide, \.showingRestoreSheet, \.showingExportSheet, \.showingDeleteAllSheet, \.showingRenameMacSheet,
        ]
        for cover in covers {
            state[keyPath: cover] = true
            state.searchSettings()
            XCTAssertEqual(state.settingsSearchRequests, 1)
            state[keyPath: cover] = false
        }
    }

    // MARK: - The real field

    private func open() {
        state.showingSettings = true
        window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 400, height: 640), styleMask: [.titled], backing: .buffered, defer: false)
        window.isReleasedWhenClosed = false
        window.contentView = NSHostingView(rootView: PopoverRootView(state: state))
        settle()
    }

    private func settle() {
        window.contentView?.layoutSubtreeIfNeeded()
        RunLoop.main.run(until: Date().addingTimeInterval(0.15))
    }

    private func all<T: NSView>(_ type: T.Type) -> [T] {
        func find(_ v: NSView) -> [T] { ((v as? T).map { [$0] } ?? []) + v.subviews.flatMap(find) }
        return find(window.contentView!)
    }

    private var field: NSTextField? { all(NSTextField.self).first { $0.isEditable } }
    private var editor: NSTextView? { window.firstResponder as? NSTextView }

    func testTypingFiltersAndEscapeEmptiesTheField() throws {
        open()
        XCTAssertNil(editor, "the field does not take the focus by itself")
        XCTAssertFalse(state.settingsSearchFocused)

        XCTAssertTrue(window.makeFirstResponder(try XCTUnwrap(field)))
        settle()
        XCTAssertTrue(state.settingsSearchFocused)
        editor?.insertText("theme", replacementRange: editor!.selectedRange())
        settle()
        XCTAssertEqual(state.settingsQuery, "theme")

        state.handleEscape()
        settle()
        XCTAssertEqual(field?.stringValue, "")
        XCTAssertNotNil(editor, "still in the field")
        state.handleEscape()
        settle()
        XCTAssertNil(editor)
        XCTAssertTrue(state.showingSettings)
    }

    func testCmdFFocusesTheFieldAndSelectsItsText() throws {
        open()
        state.searchSettings()
        settle()
        XCTAssertNotNil(editor)
        editor?.insertText("theme", replacementRange: editor!.selectedRange())
        settle()
        XCTAssertEqual(editor?.selectedRange(), NSRange(location: 5, length: 0))
        state.searchSettings()
        settle()
        XCTAssertEqual(editor?.selectedRange(), NSRange(location: 0, length: 5), "again while it has the focus")
        state.settingsSearchFocused = false
        settle()
        XCTAssertNil(editor)
        state.searchSettings()
        settle()
        XCTAssertEqual(editor?.selectedRange(), NSRange(location: 0, length: 5))
    }

    func testThePageGoesToTheTopOnEachChange() throws {
        open()
        let scroll = try XCTUnwrap(all(NSScrollView.self).first), top = scroll.contentView.bounds.origin.y
        for query in ["o", ""] {
            scroll.contentView.scroll(to: NSPoint(x: 0, y: 300))
            scroll.reflectScrolledClipView(scroll.contentView)
            settle()
            XCTAssertNotEqual(scroll.contentView.bounds.origin.y, top)
            state.settingsQuery = query
            settle()
            XCTAssertEqual(scroll.contentView.bounds.origin.y, top, accuracy: 0.5, "after \"\(query)\"")
        }
    }

    func testRemindersStillScrollsToGachaDailies() throws {
        open()
        let scroll = try XCTUnwrap(all(NSScrollView.self).first), top = scroll.contentView.bounds.origin.y
        state.openDailies()
        settle()
        state.openReminderSettings()
        settle()
        settle()
        XCTAssertGreaterThan(try XCTUnwrap(all(NSScrollView.self).first).contentView.bounds.origin.y, top + 200)
    }
}

import Foundation
import TimeSinkCore

/// Whether TimeSink may show notifications. `unavailable` when it does not run from an app bundle (`swift run`, tests).
public enum NotificationAccess: Sendable {
    case unavailable, notAsked, allowed, refused
}

extension AppState {
    // MARK: - Reading

    /// Dailies always read every device: neither the device scope nor the Games filter changes them.
    public func refreshDailies() {
        do {
            let now = Date()
            // Only the Dailies screen shows the history.
            let read = try DailiesQuery.run(db: db, now: now, zone: .current, days: showingDailies ? DailiesQuery.historyDays : 1)
            if read != dailies { dailies = read }
            let unset = try DailyStore.unset(db: db, skipped: DailySettings.skipped(db))
            if unset != gamesToSetUp { gamesToSetUp = unset }
        } catch {
            NSLog("Error reading dailies: \(error)")
        }
        onDailiesChanged?()
    }

    /// When the next reminder would really show: nil also while macOS does not let TimeSink notify.
    public var nextReminderUtc: Int64? {
        guard notificationAccess != .refused else { return nil }
        return DailyReminders.next(dailies, settings: reminderSettings, now: Date(timeIntervalSince1970: TimeInterval(liveNowUtc)), zone: .current)
    }

    /// The Next reminder tile. "Off" is a choice, here or in System Settings; "None" means there is nothing to remind of, as on Windows.
    public var nextReminderText: String {
        if let at = nextReminderUtc { return Formatters.clock12(at) }
        return dailies.count == 0 || (reminderSettings.anyOn && notificationAccess != .refused) ? "None" : "Off"
    }

    // MARK: - Writing

    public func dailySetup(appId: Int64) -> DailySetup? {
        (try? DailyStore.get(db: db, appId: appId)) ?? nil
    }

    public func saveDaily(appId: Int64, _ setup: DailySetup) {
        saveDailies([(appId, setup)])
    }

    /// The setup card: stores the games given a time and does not offer the blank ones again.
    public func setUpDailies(times: [Int64: Int], skipping blank: [Int64]) {
        skipDailies(blank)
        saveDailies(times.sorted { $0.key < $1.key }.map { ($0.key, DailySetup(resetMinute: $0.value)) })
    }

    public func skipDailies(_ appIds: [Int64]) {
        guard !appIds.isEmpty else { return }
        DailySettings.setSkipped(db, DailySettings.skipped(db).union(appIds))
        refreshDailies()
    }

    private func saveDailies(_ changes: [(appId: Int64, setup: DailySetup)]) {
        do {
            for c in changes {
                try DailyStore.save(db: db, appId: c.appId, setup: c.setup, nowUtc: Int64(Date().timeIntervalSince1970))
            }
        } catch {
            NSLog("Failed to save a Daily: \(error)")
        }
        // Exported right away, as classification edits are (decision 202).
        syncHost?.syncNow()
        if changes.contains(where: { $0.setup.enabled && $0.setup.resetMinute != nil }) { onReminderWanted?() }
        if let onTick = onTickRequest { onTick() } else { refresh() }
    }

    public func setDailiesFolded(_ folded: Bool) {
        dailiesFolded = folded
        DailySettings.set(db, SettingKeys.dailiesFolded, folded ? "true" : "false")
    }

    public func setDailiesEnabled(_ on: Bool) {
        reminderSettings.enabled = on
        DailySettings.set(db, SettingKeys.dailiesEnabled, on ? "true" : "false")
        reminderChanged(wanted: on)
    }

    public func setEveningReminder(_ minute: Int?) {
        reminderSettings.eveningMinute = minute
        DailySettings.set(db, SettingKeys.dailiesEvening, ReminderSettings.stored(eveningMinute: minute))
        reminderChanged(wanted: minute != nil)
    }

    public func setLastCall(_ hours: Int) {
        reminderSettings.lastCallHours = hours
        DailySettings.set(db, SettingKeys.dailiesLastCall, String(hours))
        reminderChanged(wanted: hours > 0)
    }

    public func setRemindLater(_ on: Bool) {
        reminderSettings.remindLater = on
        DailySettings.set(db, SettingKeys.dailiesRemindLater, on ? "true" : "false")
        reminderChanged(wanted: on)
    }

    private func reminderChanged(wanted: Bool) {
        if wanted { onReminderWanted?() }
        refreshDailies()
    }

    // MARK: - Navigation

    /// Shows the Dailies screen from anywhere, over whatever is open.
    public func openDailies() {
        showingKeyboardGuide = false
        showingAppIconPicker = false
        lookPicker = nil
        showingRenameMacSheet = false
        showingDeleteAllSheet = false
        showingExportSheet = false
        showingRestoreSheet = false
        showingDevicesSync = false
        appSettingsShowingMerge = false
        appSettingsShowingClearConfirm = false
        appSettingsShowingStopConfirm = false
        appDetailShowingSettings = false
        addAppEditingAppId = nil
        todayEditingAppId = nil
        dailiesEditingAppId = nil
        showingSettings = false
        showingAddApp = false
        selectedAppDetailId = nil
        selectedTab = .today
        daysBack = 0
        showingDailies = true
        refresh()
    }

    /// Settings, scrolled to Gacha dailies. Back returns to the Dailies screen.
    public func openReminderSettings() {
        showingDevicesSync = false
        resetSettingsSearch()
        settingsScrollToDailies = true
        showingSettings = true
    }

    /// Closing a game's App settings returns to the Dailies screen, with what was changed.
    public func closeDailiesAppSettings() {
        dailiesEditingAppId = nil
        refresh()
    }

    func leaveDailies() {
        showingDailies = false
        dailiesEditingAppId = nil
    }
}

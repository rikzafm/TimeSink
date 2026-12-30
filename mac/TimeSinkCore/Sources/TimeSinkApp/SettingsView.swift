import SwiftUI
import AppKit
import TimeSinkCore

public struct SettingsView: View {
    @ObservedObject public var state: AppState

    @State private var backupStatusText: String = "Run"
    @State private var isBackingUp: Bool = false
    @State private var pendingRestoreFile: String = ""
    @State private var restoreInspection: BackupInspection?
    @State private var restoreStatusMessage: String?
    @State private var deleteAllConfirmText: String = ""
    @State private var renameMacText: String = ""
    @State private var searchSelection: TextSelection?
    @FocusState private var searchFocused: Bool

    public init(state: AppState) {
        self.state = state
    }

    public var body: some View {
        Group {
            if state.showingDevicesSync {
                DevicesSyncView(state: state)
            } else if let look = state.lookPicker {
                LookPickerView(state: state, setting: look)
            } else if state.showingAppIconPicker {
                AppIconPickerView(state: state)
            } else if state.showingKeyboardGuide {
                KeyboardGuideView(state: state)
            } else {
                mainSettingsView
            }
        }
        .frame(width: 400, height: 640)
        .background(ThemeColors.background)
        .sheet(isPresented: $state.showingRestoreSheet) {
            restoreSheetView
        }
        .sheet(isPresented: $state.showingExportSheet) {
            exportSheetView
        }
        .sheet(isPresented: $state.showingDeleteAllSheet) {
            deleteAllSheetView
        }
        .sheet(isPresented: $state.showingRenameMacSheet) {
            renameMacSheetView
        }
    }

    // MARK: - The page

    /// One row of the page. Sections take nothing else, so everything on the page has an id, and its texts in `SettingsRow`.
    struct PageRow: Identifiable {
        let id: SettingsRowID
        let view: AnyView
    }

    struct PageSection: Identifiable {
        let id: SettingsSectionID
        let rows: [PageRow]
    }

    /// What the search box leaves of the page: the matching rows, and the sections that have one.
    static func visible(_ page: [PageSection], query: String, otherDevice: Bool) -> [PageSection] {
        let shown = SettingsSearch.match(query, in: SettingsRow.all(otherDevice: otherDevice))
        return page.compactMap { section in
            let rows = section.rows.filter { shown.contains($0.id) }
            return rows.isEmpty ? nil : PageSection(id: section.id, rows: rows)
        }
    }

    private var mainSettingsView: some View {
        VStack(spacing: 0) {
            VStack(spacing: 0) {
                pageHeader
                SearchField(placeholder: "Search settings", text: $state.settingsQuery, focus: $searchFocused, selection: $searchSelection, clears: true)
                    .padding(.horizontal, 14)
                    .padding(.top, 2)
                    .padding(.bottom, 10)
            }
            .bottomRule()

            ScrollViewReader { scroller in
                ScrollView(.vertical, showsIndicators: false) {
                    pageContent
                        .id("top")
                }
                .onAppear {
                    state.onReadNotificationAccess?()
                    guard state.settingsScrollToDailies else { return }
                    state.settingsScrollToDailies = false
                    DispatchQueue.main.async { scroller.scrollTo(SettingsSectionID.dailies, anchor: .top) }
                }
                .onChange(of: state.settingsQuery) { scroller.scrollTo("top", anchor: .top) }
            }
        }
        .onChange(of: searchFocused) { _, focused in state.settingsSearchFocused = focused }
        .onChange(of: state.settingsSearchFocused) { _, focused in searchFocused = focused }
        .onChange(of: state.settingsSearchRequests) {
            // Cmd+F: what is there is selected, so typing replaces it.
            searchFocused = true
            let query = state.settingsQuery
            DispatchQueue.main.async { searchSelection = TextSelection(range: query.startIndex..<query.endIndex) }
        }
        .onDisappear { state.settingsSearchFocused = false }
    }

    private var pageHeader: some View {
        HStack(spacing: 6) {
            Button(action: {
                state.showingSettings = false
            }) {
                HStack(spacing: 4) {
                    Text("‹").font(.system(size: 16))
                    Text("Back").font(.system(size: 13))
                }
                .foregroundColor(ThemeColors.accent)
                .padding(.horizontal, 8)
                .frame(height: 28)
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .clickableCursor()

            Text("Settings")
                .font(.system(size: 14, weight: .semibold))
                .foregroundColor(ThemeColors.textPrimary)
                .frame(maxWidth: .infinity)
                .padding(.trailing, 56)
        }
        .padding(.horizontal, 10)
        .frame(height: 44)
    }

    private var pageContent: some View {
        let sections = Self.visible(page, query: state.settingsQuery, otherDevice: state.hasMultipleDevices)
        return VStack(spacing: 14) {
            ForEach(sections) { section in
                VStack(alignment: .leading, spacing: 6) {
                    Text(section.id.title)
                        .caps(10)
                        .padding(.horizontal, 4)
                    VStack(spacing: 0) {
                        ForEach(section.rows) { row in
                            if row.id != section.rows.first?.id { settingsRule }
                            row.view
                        }
                    }
                    .card()
                }
                .id(section.id)
            }
            if sections.isEmpty {
                Text("No setting matches “\(state.settingsQuery.trimmingCharacters(in: .whitespaces))”.")
                    .font(.system(size: 12))
                    .foregroundColor(ThemeColors.textMuted)
                    .multilineTextAlignment(.center)
                    .frame(maxWidth: .infinity)
                    .padding(.top, 28)
            }
        }
        .padding(.horizontal, 14)
        .padding(.top, 10)
        .padding(.bottom, 14)
    }

    private var settingsRule: some View {
        Rectangle().fill(ThemeColors.borderSubtle).frame(height: 1)
    }

    /// The whole page. The order never changes; the search box only hides rows.
    var page: [PageSection] {
        [
            PageSection(id: .general, rows: [
                switchRow(.openAtLogin, Binding(get: { state.openAtLogin }, set: { state.setOpenAtLogin($0) })),
                segmentedRow(.weekStart, ["Mon", "Sun", "Sat"], Binding(get: { WeekStart.parse(state.weekStart).rawValue }, set: { state.setWeekStart($0) })),
                linkRow(.keyboardShortcuts, action: { state.showingKeyboardGuide = true }) {
                    HStack(spacing: 4) {
                        Text("View")
                        Text("›")
                    }
                    .font(.system(size: 12))
                    .foregroundColor(ThemeColors.accent)
                },
            ]),
            PageSection(id: .tracking, rows: [
                switchRow(.pauseWhileSleep, Binding(get: { state.pauseWhileSleep }, set: { state.setPauseWhileSleep($0) })),
                switchRow(.countWhenLocked, Binding(get: { state.countWhenLocked }, set: { state.setCountWhenLocked($0) })),
                segmentedRow(.minSession, [5, 15, 30], Binding(get: { state.minSessionSeconds }, set: { state.setMinSessionSeconds($0) })),
            ]),
            PageSection(id: .dailies, rows: dailiesRows),
            PageSection(id: .appearance, rows: [
                segmentedRow(.theme, ["System", "Dark", "Light"], Binding(get: { state.theme }, set: { state.setTheme($0) })),
                segmentedRow(.accent, ["Lime", "Blue", "Pink"], Binding(get: { state.accent }, set: { state.setAccent($0) })),
                switchRow(.menuBarTime, Binding(get: { state.showMenuBarTime }, set: { state.setShowMenuBarTime($0) })),
                linkRow(.todayLayout, action: { state.lookPicker = .todayLayout }) { linkValue(state.todayLayout.label) },
                linkRow(.header, action: { state.lookPicker = .header }) { linkValue(state.headerStyle.label) },
                linkRow(.appIcon, action: { state.showingAppIconPicker = true }) { appIconValue },
            ]),
            PageSection(id: .devices, rows: [
                linkRow(.sync, desc: syncDescription, action: { state.showingDevicesSync = true }) { linkValue(state.syncEnabled ? "On" : "Off") },
                linkRow(.deviceName, action: {
                    renameMacText = state.localDeviceName
                    state.showingRenameMacSheet = true
                }) { linkValue(state.localDeviceName) },
                row(.shortDeviceNames, labelSpacing: 2, spacing: nil) {
                    Toggle("", isOn: Binding(get: { state.shortDeviceNames }, set: { state.setShortDeviceNames($0) }))
                        .labelsHidden()
                        .toggleStyle(SwitchToggleStyle(tint: ThemeColors.accent))
                        .clickableCursor()
                },
            ]),
            PageSection(id: .backup, rows: [
                segmentedRow(.automaticBackup, ["Off", "Daily", "Weekly"], Binding(get: { state.backupMode }, set: { state.setBackupMode($0) })),
                actionRow(.backUpNow, backupStatusText, desc: state.lastBackupUtc > 0 ? "Last backup: \(timeAgo(state.lastBackupUtc))" : "No backup made yet", enabled: !isBackingUp, action: handleBackupNow),
                actionRow(.restore, "Choose file…", action: chooseRestoreFile),
                actionRow(.export, "Export…") { state.showingExportSheet = true },
                actionRow(.deleteHistory, "Delete…", color: ThemeColors.danger, labelColor: ThemeColors.danger) {
                    deleteAllConfirmText = ""
                    state.showingDeleteAllSheet = true
                },
            ]),
            PageSection(id: .about, rows: [row(.about) { EmptyView() }]),
        ]
    }

    // MARK: - Gacha dailies

    private var dailiesRows: [PageRow] {
        let settings = state.reminderSettings
        let on = settings.enabled
        let reminders = [
            reminderRow(.eveningReminder) {
                Menu {
                    ForEach(ReminderSettings.evenings, id: \.self) { stored in
                        let minute = ResetTime.parse(stored)
                        Button(action: { state.setEveningReminder(minute) }) {
                            HStack {
                                Text(SettingsRow.eveningText(minute))
                                if settings.eveningMinute == minute { Image(systemName: "checkmark") }
                            }
                        }
                    }
                } label: {
                    Text(SettingsRow.eveningText(settings.eveningMinute))
                        .font(.system(size: 12, weight: .medium))
                        .foregroundColor(ThemeColors.textPrimary)
                }
                .menuStyle(.borderlessButton)
                .fixedSize()
                .clickableCursor(on)
                .accessibilityLabel("Evening reminder")
            },
            reminderRow(.lastCall) {
                segmented(ReminderSettings.lastCalls.map { ($0, SettingsRow.lastCallText($0)) }, Binding(get: { settings.lastCallHours }, set: { state.setLastCall($0) }))
            },
            reminderRow(.remindOnWake) {
                TSSwitch(isOn: Binding(get: { settings.remindLater }, set: { state.setRemindLater($0) }))
                    .accessibilityLabel("Remind me on wake")
            },
            linkRow(.dailiesGames, labelSpacing: 1, spacing: 10, enabled: on, action: { state.openDailies() }) {
                (Text(state.dailies.count == 1 ? "1 game" : "\(state.dailies.count) games").foregroundColor(ThemeColors.textDim) + Text(" ›").foregroundColor(ThemeColors.textMuted))
                    .font(.system(size: 12))
            },
        ]
        return [switchRow(.dailiesEnabled, Binding(get: { on }, set: { state.setDailiesEnabled($0) }))]
            + reminders.map { row in
                PageRow(id: row.id, view: AnyView(row.view.disabled(!on).opacity(on ? 1 : 0.6))) // disabled controls dim themselves too
            }
    }

    /// A reminder row. While macOS does not let TimeSink notify, it says so and links to where that is changed.
    private func reminderRow<Trailing: View>(_ id: SettingsRowID, @ViewBuilder trailing: () -> Trailing) -> PageRow {
        switch state.notificationAccess {
        case .refused:
            return blockedRow(id, "Notifications are off. ", "Open System Settings", trailing) { DailiesNotifier.openSystemSettings() }
        case .notAsked where state.dailies.count > 0:
            return blockedRow(id, "Not allowed to notify yet. ", "Allow…", trailing) { state.onReminderWanted?() }
        default:
            return row(id, trailing: trailing)
        }
    }

    private func blockedRow<Trailing: View>(_ id: SettingsRowID, _ why: String, _ link: String, _ trailing: () -> Trailing, action: @escaping () -> Void) -> PageRow {
        framed(id, spacing: 10) {
            VStack(alignment: .leading, spacing: 1) {
                Text(text(id).label)
                    .font(.system(size: 13))
                    .foregroundColor(ThemeColors.textPrimary)
                Button(action: action) {
                    (Text(why).foregroundColor(ThemeColors.warning) + Text(link).foregroundColor(ThemeColors.accent))
                        .font(.system(size: 11))
                        .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                .clickableCursor(state.reminderSettings.enabled)
            }
            Spacer()
            trailing()
        }
    }

    // MARK: - Row Helpers

    private func text(_ id: SettingsRowID) -> SettingsRow { .of(id, otherDevice: state.hasMultipleDevices) }

    private func rowLabels(_ label: String, _ desc: String, spacing: CGFloat = 1, color: Color = ThemeColors.textPrimary) -> some View {
        VStack(alignment: .leading, spacing: spacing) {
            Text(label)
                .font(.system(size: 13))
                .foregroundColor(color)
            if !desc.isEmpty {
                Text(desc)
                    .font(.system(size: 11))
                    .foregroundColor(ThemeColors.textMuted)
            }
        }
    }

    private func framed<Content: View>(_ id: SettingsRowID, spacing: CGFloat?, @ViewBuilder content: () -> Content) -> PageRow {
        PageRow(id: id, view: AnyView(
            HStack(spacing: spacing) { content() }
                .padding(.horizontal, 12)
                .padding(.vertical, 6)
                .frame(minHeight: 44)
        ))
    }

    /// The row's texts on the left and a control on the right. `desc` replaces a description that depends on the state.
    private func row<Trailing: View>(
        _ id: SettingsRowID, desc: String? = nil, labelSpacing: CGFloat = 1, spacing: CGFloat? = 10, labelColor: Color = ThemeColors.textPrimary,
        @ViewBuilder trailing: () -> Trailing
    ) -> PageRow {
        let text = text(id)
        return framed(id, spacing: spacing) {
            rowLabels(text.label, desc ?? text.desc, spacing: labelSpacing, color: labelColor)
            Spacer()
            trailing()
        }
    }

    private func switchRow(_ id: SettingsRowID, _ isOn: Binding<Bool>) -> PageRow {
        row(id) { TSSwitch(isOn: isOn) }
    }

    private func segmented<T: Hashable>(_ options: [(T, String)], _ selection: Binding<T>) -> some View {
        Segmented(options: options, selection: selection, hPad: 8, radius: 7, fill: Tokens.well, border: ThemeColors.borderSubtle)
    }

    /// The labels of `values` are the row's options, in the same order.
    private func segmentedRow<T: Hashable>(_ id: SettingsRowID, _ values: [T], _ selection: Binding<T>) -> PageRow {
        row(id) { segmented(Array(zip(values, text(id).options)), selection) }
    }

    /// A row that is one button and leads to another screen.
    private func linkRow<Value: View>(
        _ id: SettingsRowID, desc: String? = nil, labelSpacing: CGFloat = 2, spacing: CGFloat? = nil, enabled: Bool = true,
        action: @escaping () -> Void, @ViewBuilder value: () -> Value
    ) -> PageRow {
        let content = row(id, desc: desc, labelSpacing: labelSpacing, spacing: spacing, trailing: value).view
        return PageRow(id: id, view: AnyView(
            Button(action: action) { content.contentShape(Rectangle()) }
                .buttonStyle(.plain)
                .clickableCursor(enabled)
        ))
    }

    private func linkValue(_ value: String) -> some View {
        HStack(spacing: 4) {
            Text(value).foregroundColor(ThemeColors.textDim)
            Text("›").foregroundColor(ThemeColors.textMuted)
        }
        .font(.system(size: 12))
    }

    /// A row with a text button on the right.
    private func actionRow(
        _ id: SettingsRowID, _ title: String, desc: String? = nil, color: Color = ThemeColors.accent, labelColor: Color = ThemeColors.textPrimary, enabled: Bool = true,
        action: @escaping () -> Void
    ) -> PageRow {
        row(id, desc: desc, labelSpacing: 2, spacing: nil, labelColor: labelColor) {
            Button(action: action) {
                Text(title)
                    .font(.system(size: 12, weight: .semibold))
                    .foregroundColor(color)
                    .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .disabled(!enabled)
            .clickableCursor(enabled)
        }
    }

    private var appIconValue: some View {
        HStack(spacing: 6) {
            let currentId = state.appIcon
            if let entry = IconCatalogue.find(currentId) {
                if let thumb = IconCatalogue.image(for: currentId, size: 20, accentColor: NSColor(ThemeColors.accent)) {
                    Image(nsImage: thumb)
                        .resizable()
                        .interpolation(.high)
                        .aspectRatio(contentMode: .fit)
                        .frame(width: 20, height: 20)
                        .cornerRadius(4)
                }
                Text(entry.name)
                    .font(.system(size: 12))
                    .foregroundColor(ThemeColors.textDim)
            }
            Text("›")
                .font(.system(size: 12))
                .foregroundColor(ThemeColors.textMuted)
        }
    }

    private var syncDescription: String {
        if !state.syncEnabled { return "Off" }
        if state.syncFolder.isEmpty { return "No sync folder set" }
        let name = URL(fileURLWithPath: state.syncFolder).lastPathComponent
        return state.syncFolder.contains("OneDrive") ? "OneDrive · \(name) folder" : "\(name) folder"
    }

    // MARK: - Handlers

    private func handleBackupNow() {
        isBackingUp = true
        backupStatusText = "Backing up..."
        Task { @MainActor in
            let res = state.backupNow()
            if res.success {
                backupStatusText = "Done ✓"
            } else {
                backupStatusText = "Failed"
            }
            try? await Task.sleep(nanoseconds: 2_000_000_000)
            backupStatusText = "Run"
            isBackingUp = false
        }
    }

    private func chooseRestoreFile() {
        let panel = NSOpenPanel()
        panel.title = "Choose TimeSink Backup File"
        panel.allowedContentTypes = []
        panel.canChooseFiles = true
        panel.canChooseDirectories = false
        panel.allowsMultipleSelection = false
        if panel.runModal() == .OK, let url = panel.url {
            let file = url.path
            do {
                let inspection = try BackupService.inspect(backupFile: file)
                self.pendingRestoreFile = file
                self.restoreInspection = inspection
                self.restoreStatusMessage = nil
                self.state.showingRestoreSheet = true
            } catch {
                let alert = NSAlert()
                alert.messageText = "Cannot Restore Backup"
                alert.informativeText = error.localizedDescription
                alert.runModal()
            }
        }
    }

    private func timeAgo(_ utcSeconds: Int64) -> String {
        guard utcSeconds > 0 else { return "never" }
        let span = Date().timeIntervalSince1970 - Double(utcSeconds)
        if span < 60 { return "just now" }
        let mins = Int(span / 60)
        if mins < 60 { return "\(mins) min ago" }
        let hours = Int(span / 3600)
        if hours < 24 { return "\(hours) h ago" }
        let days = Int(span / 86400)
        return "\(days) d ago"
    }

    // MARK: - Sheets

    // Restore Sheet
    private var restoreSheetView: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text("Restore Backup")
                .font(.system(size: 14, weight: .bold))
                .foregroundColor(ThemeColors.textPrimary)

            if let insp = restoreInspection {
                let fileName = URL(fileURLWithPath: pendingRestoreFile).lastPathComponent
                Text("Backup file: \(fileName)\nCreated: \(insp.manifest.createdUtc)\nContains: \(insp.apps) apps, \(insp.sessions) runs" + (insp.needsMigration ? "\n(Requires schema migration)" : ""))
                    .font(.system(size: 12))
                    .foregroundColor(ThemeColors.textDim)
                    .lineSpacing(2)

                Text("Replace replaces the live database with this backup after making a safety copy. Merge adds apps and runs from the backup into your existing history.")
                    .font(.system(size: 11))
                    .foregroundColor(ThemeColors.textMuted)
                    .lineSpacing(2)
            }

            if let msg = restoreStatusMessage {
                Text(msg)
                    .font(.system(size: 11, weight: .semibold))
                    .foregroundColor(ThemeColors.accent)
            }

            HStack {
                Button("Cancel") {
                    state.showingRestoreSheet = false
                }
                .buttonStyle(.plain)
                .foregroundColor(ThemeColors.textMuted)
                .clickableCursor()

                Spacer()

                Button("Merge") {
                    do {
                        let res = try state.restore(from: pendingRestoreFile, replace: false)
                        restoreStatusMessage = res
                        DispatchQueue.main.asyncAfter(deadline: .now() + 1.5) {
                            state.showingRestoreSheet = false
                        }
                    } catch {
                        restoreStatusMessage = "Error: \(error.localizedDescription)"
                    }
                }
                .buttonStyle(.borderedProminent)
                .tint(ThemeColors.accent)
                .clickableCursor()

                Button("Replace") {
                    do {
                        let res = try state.restore(from: pendingRestoreFile, replace: true)
                        restoreStatusMessage = res
                        DispatchQueue.main.asyncAfter(deadline: .now() + 1.5) {
                            state.showingRestoreSheet = false
                        }
                    } catch {
                        restoreStatusMessage = "Error: \(error.localizedDescription)"
                    }
                }
                .buttonStyle(.borderedProminent)
                .tint(ThemeColors.warning)
                .clickableCursor()
            }
        }
        .padding(20)
        .frame(width: 360)
        .background(ThemeColors.surface)
    }

    // Export Sheet
    private var exportSheetView: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text("Export Data")
                .font(.system(size: 14, weight: .bold))
                .foregroundColor(ThemeColors.textPrimary)

            Text("Export every tracked run and daily totals into CSV spreadsheets or a single JSON file.")
                .font(.system(size: 12))
                .foregroundColor(ThemeColors.textDim)

            HStack {
                Button("Cancel") {
                    state.showingExportSheet = false
                }
                .buttonStyle(.plain)
                .foregroundColor(ThemeColors.textMuted)
                .clickableCursor()

                Spacer()

                Button("Export CSV…") {
                    state.showingExportSheet = false
                    let panel = NSOpenPanel()
                    panel.title = "Select Folder for CSV Export"
                    panel.canChooseFiles = false
                    panel.canChooseDirectories = true
                    panel.canCreateDirectories = true
                    if panel.runModal() == .OK, let url = panel.url {
                        _ = try? state.exportCsv(folder: url.path)
                    }
                }
                .buttonStyle(.borderedProminent)
                .tint(ThemeColors.accent)
                .clickableCursor()

                Button("Export JSON…") {
                    state.showingExportSheet = false
                    let panel = NSSavePanel()
                    panel.title = "Export JSON File"
                    panel.nameFieldStringValue = "timesink-export.json"
                    if panel.runModal() == .OK, let url = panel.url {
                        try? state.exportJson(file: url.path)
                    }
                }
                .buttonStyle(.borderedProminent)
                .tint(ThemeColors.accent)
                .clickableCursor()
            }
        }
        .padding(20)
        .frame(width: 340)
        .background(ThemeColors.surface)
    }

    // Delete All History Sheet
    private var deleteAllSheetView: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text("Delete All History")
                .font(.system(size: 14, weight: .bold))
                .foregroundColor(ThemeColors.danger)

            Text("This permanently deletes all recorded history, daily totals, and cached icons. Tracked app lists and settings are preserved.\n\nType DELETE to confirm:")
                .font(.system(size: 12))
                .foregroundColor(ThemeColors.textDim)

            TextField("DELETE", text: $deleteAllConfirmText)
                .textFieldStyle(.roundedBorder)

            HStack {
                Spacer()
                Button("Cancel") {
                    state.showingDeleteAllSheet = false
                }
                .buttonStyle(.plain)
                .foregroundColor(ThemeColors.textMuted)
                .clickableCursor()

                Button("Delete") {
                    if deleteAllConfirmText.trimmingCharacters(in: .whitespaces) == "DELETE" {
                        try? state.deleteAllHistory(confirmation: "DELETE")
                        state.showingDeleteAllSheet = false
                    }
                }
                .buttonStyle(.borderedProminent)
                .tint(ThemeColors.danger)
                .disabled(deleteAllConfirmText.trimmingCharacters(in: .whitespaces) != "DELETE")
                .clickableCursor(deleteAllConfirmText.trimmingCharacters(in: .whitespaces) == "DELETE")
            }
        }
        .padding(20)
        .frame(width: 340)
        .background(ThemeColors.surface)
    }

    // Rename Mac Sheet
    private var renameMacSheetView: some View {
        VStack(alignment: .leading, spacing: 14) {
            Text("Rename this Mac")
                .font(.system(size: 14, weight: .bold))
                .foregroundColor(ThemeColors.textPrimary)

            Text("Enter a new display name for this Mac:")
                .font(.system(size: 12))
                .foregroundColor(ThemeColors.textMuted)

            TextField("Device name", text: $renameMacText)
                .textFieldStyle(.roundedBorder)

            HStack {
                Spacer()
                Button("Cancel") {
                    state.showingRenameMacSheet = false
                }
                .buttonStyle(.plain)
                .foregroundColor(ThemeColors.textMuted)
                .clickableCursor()

                Button("Save") {
                    state.renameDevice(deviceId: state.localDeviceId, newName: renameMacText)
                    state.showingRenameMacSheet = false
                }
                .buttonStyle(.borderedProminent)
                .tint(ThemeColors.accent)
                .clickableCursor()
            }
        }
        .padding(20)
        .frame(width: 320)
        .background(ThemeColors.surface)
    }
}

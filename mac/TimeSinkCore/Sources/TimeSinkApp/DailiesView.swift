import SwiftUI
import TimeSinkCore

/// Every Daily with its last seven Game days, over the Today tab.
public struct DailiesView: View {
    @ObservedObject var state: AppState

    public init(state: AppState) {
        self.state = state
    }

    private var now: Int64 { state.liveNowUtc }

    public var body: some View {
        ZStack {
            VStack(spacing: 0) {
                header
                ScrollView(.vertical, showsIndicators: false) {
                    VStack(alignment: .leading, spacing: 0) {
                        tiles
                        if state.dailies.count == 0 {
                            Text("No game has a reset time yet. Set one in the App settings of a Gacha app.")
                                .font(.system(size: 12))
                                .foregroundColor(ThemeColors.textMuted)
                                .padding(.top, 16)
                        } else {
                            list("TO DO", state.dailies.left).padding(.top, 16)
                            list("DONE", state.dailies.done).padding(.top, 14)
                            legend.padding(.top, 14)
                        }
                    }
                    .padding(.horizontal, 14)
                    .padding(.top, 4)
                    .padding(.bottom, 10)
                }
                footer
            }
            .background(ThemeColors.background)

            if let appId = state.dailiesEditingAppId {
                AppSettingsSheet(state: state, appId: appId) { state.closeDailiesAppSettings() }
            }
        }
        .frame(width: 400, height: 640)
    }

    private var header: some View {
        HStack(spacing: 6) {
            Button(action: { state.showingDailies = false }) {
                HStack(spacing: 4) {
                    Text("‹").font(.system(size: 16))
                    Text("Today").font(.system(size: 13))
                }
                .foregroundColor(ThemeColors.accent)
                .padding(.horizontal, 8)
                .frame(height: 28)
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .clickableCursor()
            .frame(maxWidth: .infinity, alignment: .leading)

            Text("Dailies")
                .font(.system(size: 14, weight: .semibold))
                .foregroundColor(ThemeColors.textPrimary)

            Button(action: { state.openReminderSettings() }) {
                Text("Reminders")
                    .font(.system(size: 12))
                    .foregroundColor(ThemeColors.textDim)
                    .padding(.horizontal, 8)
                    .frame(height: 28)
                    .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .clickableCursor()
            .frame(maxWidth: .infinity, alignment: .trailing)
        }
        .padding(.horizontal, 10)
        .frame(height: 44)
    }

    private var tiles: some View {
        let d = state.dailies
        return HStack(spacing: 8) {
            tile("Next reset", d.nextResetUtc.map { ResetTime.countdown($0 - now) } ?? "—")
            tile("Done", "\(d.done.count) of \(d.count)")
            tile("Next reminder", state.nextReminderUtc.map { Formatters.clock12($0) } ?? "Off")
        }
    }

    private func tile(_ label: String, _ value: String) -> some View {
        VStack(alignment: .leading, spacing: 3) {
            Text(label)
                .font(.system(size: 10))
                .foregroundColor(ThemeColors.textMuted)
            Text(value)
                .font(.system(size: 13, weight: .semibold))
                .foregroundColor(ThemeColors.textPrimary)
                .lineLimit(1)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(.horizontal, 10)
        .padding(.vertical, 8)
        .card()
        .accessibilityElement(children: .combine)
    }

    @ViewBuilder
    private func list(_ title: String, _ dailies: [Daily]) -> some View {
        if !dailies.isEmpty {
            VStack(alignment: .leading, spacing: 4) {
                Text("\(title) · \(dailies.count)").caps(10)
                VStack(spacing: 0) {
                    ForEach(dailies) { DailyRow(state: state, daily: $0, now: now) }
                }
            }
        }
    }

    private var legend: some View {
        HStack(spacing: 12) {
            Text("Last 7 days, today on the right")
            Spacer(minLength: 0)
            legendItem(.done, "Done")
            legendItem(.missed, "Missed")
            legendItem(.currentLeft, "Today")
        }
        .font(.system(size: 10))
        .foregroundColor(ThemeColors.textMuted)
        .accessibilityHidden(true)
    }

    private func legendItem(_ cell: DailyCell, _ text: String) -> some View {
        HStack(spacing: 5) { DayCell(cell: cell); Text(text) }
    }

    private var footer: some View {
        Text("Done is detected when you open a game")
            .font(.system(size: 12))
            .foregroundColor(ThemeColors.textMuted)
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(.horizontal, 14)
            .frame(height: 44)
            .topRule()
    }
}

private struct DayCell: View {
    let cell: DailyCell

    var body: some View {
        let shape = RoundedRectangle(cornerRadius: 3)
        Group {
            switch cell {
            case .blank: Color.clear
            case .missed: shape.strokeBorder(ThemeColors.border, lineWidth: 1)
            case .done: shape.fill(ThemeColors.accentDark)
            case .currentLeft: shape.strokeBorder(ThemeColors.textMuted, lineWidth: 1)
            case .currentDone: shape.fill(ThemeColors.accent)
            }
        }
        .frame(width: 10, height: 10)
    }
}

private struct DailyRow: View {
    @ObservedObject var state: AppState
    let daily: Daily
    let now: Int64
    @State private var isHovered = false

    private var status: String {
        guard daily.done else { return DailyText.left(daily, now) }
        let opened = "Opened \(daily.openedUtc.map { Formatters.clock12($0) } ?? "")"
        return DailyText.otherDevice(daily, state).map { "\(opened) on \($0)" } ?? opened
    }

    /// "5 of the last 7 days done", counting only days the app was already tracked.
    private var history: String {
        let days = daily.cells.filter { $0 != .blank }
        return "\(days.filter { $0 == .done || $0 == .currentDone }.count) of the last \(days.count) days done"
    }

    var body: some View {
        Button(action: { state.dailiesEditingAppId = daily.appId }) {
            HStack(spacing: 12) {
                AppTile(name: daily.name, png: state.iconCache.getCachedIcon(forAppId: daily.appId))
                VStack(alignment: .leading, spacing: 1) {
                    Text(daily.name)
                        .font(.system(size: 13, weight: .bold))
                        .foregroundColor(ThemeColors.textPrimary)
                    HStack(spacing: 5) {
                        if daily.done { StrokeMark(kind: .check, color: ThemeColors.accent) }
                        Text(status)
                            .font(.system(size: 10))
                            .foregroundColor(!daily.done && daily.playingNow ? ThemeColors.accent : ThemeColors.textMuted)
                            .minimumScaleFactor(0.9) // "Not opened since 12:30 am yesterday" is just too wide
                    }
                }
                .lineLimit(1)
                .frame(maxWidth: .infinity, alignment: .leading)
                HStack(spacing: 2) {
                    ForEach(Array(daily.cells.enumerated()), id: \.offset) { DayCell(cell: $0.element) }
                }
                Text(DailyText.untilReset(daily, now))
                    .font(.system(size: 13, weight: .bold))
                    .foregroundColor(!daily.done && DailyText.isUrgent(daily.nextResetUtc, now) ? ThemeColors.warning : ThemeColors.textPrimary)
                    .fixedSize()
                    .frame(minWidth: 58, alignment: .trailing)
            }
            .frame(height: 50)
            .background(RoundedRectangle(cornerRadius: 8).fill(isHovered ? ThemeColors.surfaceActive : .clear).padding(.horizontal, -6))
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .onHover { isHovered = $0 }
        .clickableCursor()
        .accessibilityLabel("\(daily.name), \(status), resets in \(DailyText.untilReset(daily, now)), \(history)")
        .accessibilityHint("Opens its App settings")
    }
}

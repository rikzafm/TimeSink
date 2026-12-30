import SwiftUI
import TimeSinkCore

public struct TodayTabView: View {
    @ObservedObject var state: AppState

    @State private var selectedHour: Int? = nil
    @State private var hoveredSessions: [Int64: Int] = [:]
    @State private var pinnedSessions: [Int64: Int] = [:]
    @State private var stripTip: StripTip? = nil

    private struct StripTip: Equatable {
        let appId: Int64
        let text: String
        let x: CGFloat
    }

    /// Shown small on the Settings page in this layout; nil for the real tab.
    private let previewing: TodayLayout?

    public init(state: AppState, previewing: TodayLayout? = nil) {
        self.state = state
        self.previewing = previewing
    }

    private var layout: TodayLayout { previewing ?? state.todayLayout }
    private var chartOpen: Bool { previewing == nil && state.todayChartOpen }

    private var isLive: Bool { state.daysBack == 0 }
    private var effectiveNowUtc: Int64 {
        isLive ? state.liveNowUtc : (state.todayResult?.nowUtc ?? Int64(Date().timeIntervalSince1970))
    }

    private var formattedDateString: String {
        let df = DateFormatter()
        df.dateFormat = "EEE, d MMM"
        let date = Calendar.current.date(byAdding: .day, value: -state.daysBack, to: Date()) ?? Date()
        return df.string(from: date)
    }

    public var body: some View {
        ScrollView(.vertical, showsIndicators: false) {
            VStack(alignment: .leading, spacing: 8) {
                if let result = state.todayResult {
                    head(result)
                    if isLive && state.reminderSettings.enabled {
                        if state.dailies.count > 0 { DailiesCard(state: state) }
                        if !state.gamesToSetUp.isEmpty { DailiesSetupCard(state: state, games: state.gamesToSetUp) }
                    }
                    VStack(spacing: 0) {
                        ForEach(result.rows, id: \.appId) { row in
                            appRow(row, result: result)
                        }
                    }
                } else {
                    ProgressView().frame(maxWidth: .infinity, minHeight: 200)
                }
            }
            .padding(.horizontal, 16)
            .padding(.top, 10)
        }
    }

    // MARK: - The top of the page, in its four arrangements

    @ViewBuilder
    private func head(_ result: TodayResult) -> some View {
        switch layout {
        case .classic:
            VStack(alignment: .leading, spacing: 0) {
                dateSwitcher(result)
                HStack {
                    total(result, size: 34).frame(height: 40)
                    Spacer(minLength: 8)
                    runningPill(result)
                }
            }
            if state.showsDeviceSplit { deviceRow(result) }
            HourlyChartView(state: state, result: result, selectedHour: $selectedHour)
            if !state.showsDeviceSplit { tiles(result) }

        case .tidy:
            VStack(alignment: .leading, spacing: 0) {
                HStack {
                    dateSwitcher(result)
                    Spacer(minLength: 8)
                    runningPill(result)
                }
                .frame(height: 24)
                HStack {
                    total(result, size: 30)
                    Spacer(minLength: 8)
                    if state.showsDeviceSplit { onBoth(result) } else { vsYesterday(result) }
                }
                .frame(height: 38)
                .padding(.bottom, 4)
                chart(result, bars: 36, gap: 3)
                DayAxisView().padding(.top, 2)
                HStack {
                    if state.showsDeviceSplit { devices(result) } else { facts(result) }
                    Spacer(minLength: 8)
                    asleepKey(result)
                }
                .frame(height: 18)
                .padding(.top, 6)
            }
            .padding(.bottom, 4)
            hourDetail(result)

        case .sideBySide:
            VStack(alignment: .leading, spacing: 10) {
                HStack(alignment: .top, spacing: 16) {
                    VStack(alignment: .leading, spacing: 0) {
                        dateSwitcher(result)
                        total(result, size: 30).frame(height: 36).padding(.top, 1)
                        Group { if state.showsDeviceSplit { onBoth(result) } else { vsYesterday(result) } }.frame(height: 17)
                    }
                    .frame(minWidth: 154, alignment: .leading)
                    .fixedSize(horizontal: true, vertical: false)
                    VStack(spacing: 0) {
                        chart(result, bars: 40, gap: 2)
                        DayAxisView()
                    }
                }
                HStack {
                    if state.showsDeviceSplit { devices(result) } else { facts(result) }
                    Spacer(minLength: 8)
                    runningPill(result)
                }
                .frame(height: 24)
            }
            .padding(.bottom, 4)
            hourDetail(result)

        case .timeline:
            VStack(alignment: .leading, spacing: 0) {
                HStack(spacing: 0) {
                    total(result, size: 28)
                    Spacer(minLength: 8)
                    runningPill(result)
                    chartButton
                }
                .frame(height: 34)
                HStack {
                    dateSwitcher(result)
                    Spacer(minLength: 8)
                    if state.showsDeviceSplit { devices(result) } else { vsYesterday(result) }
                }
                .frame(height: 17)
                .padding(.top, 2)
                .padding(.bottom, 9)
                if chartOpen {
                    chart(result, bars: 36, gap: 3)
                    DayAxisView().padding(.top, 2)
                    HStack {
                        if state.showsDeviceSplit { onBoth(result) } else { facts(result) }
                        Spacer(minLength: 8)
                        asleepKey(result)
                    }
                    .frame(height: 18)
                    .padding(.top, 6)
                } else {
                    slimBars(result)
                }
            }
            .padding(.bottom, 2)
            hourDetail(result)
        }
    }

    private func dateSwitcher(_ result: TodayResult) -> some View {
        HStack(spacing: 0) {
            dayArrow(.left, "Previous day", enabled: result.canPrev) { state.previousDay() }
            Text(formattedDateString)
                .font(.system(size: 13))
                .foregroundColor(ThemeColors.textDim)
                .fixedSize()
            // Today has no later day to go to
            if state.daysBack > 0 { dayArrow(.right, "Next day", enabled: true) { state.nextDay() } }
        }
        .padding(.leading, -6)
        .frame(height: 17)
    }

    private func dayArrow(_ kind: StrokeMark.Kind, _ name: String, enabled: Bool, _ action: @escaping () -> Void) -> some View {
        Button(action: action) {
            StrokeMark(kind: kind)
                .frame(width: 20, height: 24)
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .disabled(!enabled)
        .opacity(enabled ? 1 : 0.35)
        .clickableCursor(enabled)
        .help(name)
        .accessibilityLabel(name)
    }

    private func total(_ result: TodayResult, size: CGFloat) -> some View {
        let uptime = result.uptimeAt(effectiveNowUtc, live: isLive)
        return HStack(alignment: .firstTextBaseline, spacing: 3) {
            Text(Formatters.paddedHM(uptime))
                .font(.system(size: size, weight: .bold))
                .tracking(-0.8)
                .foregroundColor(ThemeColors.accent)
            Text("\(uptime % 60)s")
                .font(.system(size: 14, weight: .medium))
                .foregroundColor(ThemeColors.textMuted)
        }
        .fixedSize()
        .help(state.showsDeviceSplit ? "Time any device was on" : "Mac uptime")
    }

    @ViewBuilder
    private func runningPill(_ result: TodayResult) -> some View {
        if result.runningCount > 0 {
            HStack(spacing: 9) {
                RunningDot(moving: isLive && state.popoverIsOpen)
                Text(state.deviceScope == .all ? "\(result.runningCount) running · \(state.deviceADisplayName())" : "\(result.runningCount) running")
                    .font(.system(size: 11, weight: .semibold))
                    .foregroundColor(ThemeColors.textPrimary)
                    .lineLimit(1)
            }
            .padding(.leading, 13)
            .padding(.trailing, 10)
            .frame(height: 24)
            .card(radius: 12)
        }
    }

    private var chartButton: some View {
        let name = chartOpen ? "Hide the hourly chart" : "Show the hourly chart"
        return Button(action: { withAnimation(.easeInOut(duration: 0.18)) { state.setTodayChartOpen(!state.todayChartOpen) } }) {
            StrokeMark(kind: chartOpen ? .up : .down, color: ThemeColors.textDim)
                .frame(width: 28, height: 28)
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .clickableCursor()
        .help(name)
        .accessibilityLabel(name)
        .padding(.leading, 6)
        .padding(.trailing, -8)
    }

    private func chart(_ result: TodayResult, bars: CGFloat, gap: CGFloat) -> some View {
        HourlyChartView(state: state, result: result, selectedHour: $selectedHour, style: .bare(bars: bars, gap: gap))
    }

    /// The picked hour's details. The boxed chart has its own.
    private func hourDetail(_ result: TodayResult) -> some View {
        HourlyChartView(state: state, result: result, selectedHour: $selectedHour, style: .detail)
    }

    private func asleepKey(_ result: TodayResult) -> some View {
        HourlyChartView(state: state, result: result).asleepKey(state.showsDeviceSplit ? "Asleep" : "Mac asleep")
            .font(.system(size: 10))
            .foregroundColor(ThemeColors.textMuted)
            .fixedSize()
    }

    private func vsYesterday(_ result: TodayResult) -> some View {
        let delta = result.uptimeVsYesterdaySeconds
        return Button(action: { if result.canPrev { state.previousDay() } }) {
            (Text("\(delta >= 0 ? "+" : "-")\(Formatters.paddedHM(abs(delta)))").fontWeight(.semibold).foregroundColor(delta >= 0 ? ThemeColors.accent : ThemeColors.warning)
                + Text(" vs yesterday").foregroundColor(ThemeColors.textMuted))
                .font(.system(size: 11))
                .fixedSize()
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .disabled(!result.canPrev)
        .clickableCursor(result.canPrev)
        .help("Show the previous day")
    }

    @ViewBuilder
    private func onBoth(_ result: TodayResult) -> some View {
        if result.onBothSeconds > 0 {
            Text("\(Formatters.paddedHM(result.onBothSeconds)) on both")
                .font(.system(size: 11))
                .foregroundColor(ThemeColors.textMuted)
                .fixedSize()
        }
    }

    /// The tiles as one line: first app and longest run.
    private func facts(_ result: TodayResult) -> some View {
        HStack(spacing: 18) {
            fact("First app", result.firstApp.map { Formatters.clock12($0.startUtc) } ?? "—", icon: nil, appId: result.firstApp?.appId)
            fact("Longest", result.longestSession.map { Formatters.paddedHM($0.seconds) } ?? "—", icon: result.longestSession?.appId, appId: result.longestSession?.appId)
        }
    }

    private func fact(_ name: String, _ value: String, icon: Int64?, appId: Int64?) -> some View {
        Button(action: { withAnimation(.easeInOut(duration: 0.18)) { state.todayExpandedAppId = appId } }) {
            HStack(spacing: 6) {
                Text(name).font(.system(size: 11)).foregroundColor(ThemeColors.textMuted)
                if let icon, let png = state.iconCache.getCachedIcon(forAppId: icon), let image = NSImage(data: png) {
                    Image(nsImage: image).resizable().interpolation(.high).frame(width: 14, height: 14)
                }
                Text(value).font(.system(size: 13, weight: .semibold)).foregroundColor(ThemeColors.textPrimary)
            }
            .fixedSize()
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .disabled(appId == nil)
        .clickableCursor(appId != nil)
        .help(name == "Longest" ? "Jump to the app with the longest run" : "Jump to the app you opened first")
    }

    /// "● Mac 7h 05m  ■ PC 2h 10m · off 5:00 am": the colours of the bars, so no legend is needed.
    private func devices(_ result: TodayResult) -> some View {
        let text = deviceTexts(result)
        return HStack(spacing: 12) {
            HStack(spacing: 5) { DeviceMarker(isLocal: true, size: 7); Text(text.local) }
            HStack(spacing: 5) { RoundedRectangle(cornerRadius: 2).fill(ThemeColors.deviceB).frame(width: 7, height: 7); Text(text.other) }
        }
        .font(.system(size: 11))
        .foregroundColor(ThemeColors.textDim)
        .lineLimit(1)
    }

    /// The Timeline layout's bars: this Mac over the other device, and the hours with the time now among them.
    private func slimBars(_ result: TodayResult) -> some View {
        let split = state.showsDeviceSplit && result.deviceIntervals.contains { !state.isLocalDevice($0.key) }
        let now = effectiveNowUtc
        let grows = isLive && !result.gamesOnly
        func at(_ utc: Int64) -> Double { min(1, max(0, Double(utc - result.dayStartUtc) / Double(max(1, result.dayEndUtc - result.dayStartUtc)))) }
        func spans(_ on: [UptimeInterval], growing: Bool) -> [ClosedRange<Double>] {
            on.map { at($0.startUtc)...max(at($0.startUtc), at(growing && $0.endUtc >= result.nowUtc ? max($0.endUtc, now) : $0.endUtc)) }
        }
        func naps(_ of: (String) -> Bool) -> [ClosedRange<Double>] {
            result.sleepBands.filter { of($0.deviceId ?? "") }.map { at($0.startUtc)...max(at($0.startUtc), at($0.endUtc)) }
        }
        let local = split ? result.deviceIntervals.filter { state.isLocalDevice($0.key) }.flatMap(\.value) : result.uptimeIntervals
        let other = result.deviceIntervals.filter { !state.isLocalDevice($0.key) }.flatMap(\.value)
        let hourStart = isLive ? floor(at(now) * 24) / 24 : 1
        let tip = HourlyChartView(state: state, result: result).tooltipText
        return VStack(spacing: 2) {
            DayTimelineView(on: spans(local, growing: grows), asleep: naps { !split || state.isLocalDevice($0) }, nowFrom: hourStart,
                            color: Tokens.ramp[3], nowColor: ThemeColors.accent, height: split ? 4 : 8, selectedHour: $selectedHour, tip: tip)
            if split {
                DayTimelineView(on: spans(other, growing: false), asleep: naps { !state.isLocalDevice($0) }, nowFrom: 1,
                                color: ThemeColors.deviceB, nowColor: ThemeColors.deviceB, height: 4, selectedHour: $selectedHour, tip: tip)
            }
            DayAxisView(now: isLive ? (at(now), Formatters.clock12(now)) : nil)
                .padding(.top, 1)
        }
    }

    private func deviceTexts(_ result: TodayResult) -> (local: String, other: String) {
        let elapsed = isLive ? result.elapsedAt(effectiveNowUtc) : 0
        let uptimes = result.deviceUptimes ?? [:]
        let local = uptimes.first { state.isLocalDevice($0.key) }?.value
        let remote = uptimes.first { !state.isLocalDevice($0.key) }
        var other = "\(state.deviceDisplayName(remote?.key)) \(Formatters.paddedHM(remote?.value.uptimeSeconds ?? 0))"
        if let pc = remote?.value, !pc.isLive, let last = pc.lastActiveUtc {
            other += " · off \(Formatters.formatClock(utcSeconds: last))"
        }
        return ("\(state.deviceADisplayName()) \(Formatters.paddedHM((local?.uptimeSeconds ?? 0) + elapsed))", other)
    }

    private func deviceRow(_ result: TodayResult) -> some View {
        let text = deviceTexts(result)
        return DeviceLegend(mac: text.local, pc: text.other, both: "\(Formatters.paddedHM(result.onBothSeconds)) on both")
    }

    private func tiles(_ result: TodayResult) -> some View {
        let delta = result.uptimeVsYesterdaySeconds
        var longest = "—"
        if let l = result.longestSession {
            longest = "\(Formatters.paddedHM(l.seconds)) · \(l.appName)"
        }
        return HStack(spacing: 8) {
            Button(action: {
                if let first = result.firstApp {
                    withAnimation(.easeInOut(duration: 0.18)) {
                        state.todayExpandedAppId = first.appId
                    }
                }
            }) {
                tile("FIRST APP", result.firstApp.map { Formatters.clock12($0.startUtc) } ?? "—", ThemeColors.textPrimary)
                    .contentShape(RoundedRectangle(cornerRadius: 10))
            }
            .buttonStyle(.plain)
            .disabled(result.firstApp == nil)
            .clickableCursor(result.firstApp != nil)

            Button(action: {
                if let l = result.longestSession {
                    withAnimation(.easeInOut(duration: 0.18)) {
                        state.todayExpandedAppId = l.appId
                    }
                }
            }) {
                tile("LONGEST", longest, ThemeColors.textPrimary)
                    .contentShape(RoundedRectangle(cornerRadius: 10))
            }
            .buttonStyle(.plain)
            .disabled(result.longestSession == nil)
            .clickableCursor(result.longestSession != nil)

            Button(action: {
                if result.canPrev {
                    state.previousDay()
                }
            }) {
                tile("VS YESTERDAY", "\(delta >= 0 ? "+" : "-")\(Formatters.paddedHM(abs(delta))) by now", delta >= 0 ? ThemeColors.accent : ThemeColors.warning)
                    .contentShape(RoundedRectangle(cornerRadius: 10))
            }
            .buttonStyle(.plain)
            .disabled(!result.canPrev)
            .clickableCursor(result.canPrev)
        }
    }

    private func tile(_ title: String, _ value: String, _ color: Color) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(title).caps(9)
            Text(value)
                .font(.system(size: 14, weight: .bold))
                .foregroundColor(color)
                .lineLimit(1)
                .truncationMode(.tail)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
        .padding(.horizontal, 10)
        .padding(.vertical, 7)
        .overlay(RoundedRectangle(cornerRadius: 10).strokeBorder(ThemeColors.border, lineWidth: 1))
    }

    private func remoteRunningSession(_ row: TodayAppRow) -> TodaySession? {
        guard state.deviceScope == .all else { return nil }
        return row.sessions.first { $0.isOpen && !state.isLocalDevice($0.deviceId) }
    }

    private func subtitle(_ row: TodayAppRow, result: TodayResult) -> String {
        if row.isRunning, let since = row.runningSinceUtc {
            let devName = state.deviceADisplayName()
            let where_ = state.deviceScope == .all ? "Running on \(devName)" : "Running"
            return "\(where_) · \(Formatters.paddedHM(max(0, effectiveNowUtc - since)))"
        }
        if let remote = remoteRunningSession(row) {
            let devName = state.deviceBDisplayName()
            return "Running on \(devName) · \(Formatters.paddedHM(max(0, effectiveNowUtc - remote.startUtc)))"
        }
        if let closed = row.lastClosedUtc {
            return "Closed \(Formatters.clock12(closed))"
        }
        return "\(row.sessions.count) run\(row.sessions.count == 1 ? "" : "s")"
    }

    private func isExpanded(_ row: TodayAppRow, result: TodayResult) -> Bool {
        state.todayExpandedAppId == row.appId
    }

    @ViewBuilder
    private func appRow(_ row: TodayAppRow, result: TodayResult) -> some View {
        let expanded = isExpanded(row, result: result)
        let activeIdx = hoveredSessions[row.appId] ?? pinnedSessions[row.appId]
        let isMultiDev = state.showsDeviceSplit && (row.deviceSeconds?.count ?? 0) > 1
        let hoverBinding = Binding<Int?>(
            get: { hoveredSessions[row.appId] },
            set: { hoveredSessions[row.appId] = $0 }
        )
        let pinBinding = Binding<Int?>(
            get: { pinnedSessions[row.appId] },
            set: { pinnedSessions[row.appId] = $0 }
        )
        let toggleRow = {
            withAnimation(.easeInOut(duration: 0.18)) {
                state.todayExpandedAppId = expanded ? nil : row.appId
            }
        }

        VStack(spacing: 0) {
            do {
                HStack(spacing: 12) {
                    AppTile(name: row.name, png: state.iconCache.getCachedIcon(forAppId: row.appId))
                    VStack(alignment: .leading, spacing: 0) {
                        HStack {
                            Text(row.name)
                            Spacer()
                            Text(Formatters.paddedHM(result.rowSecondsAt(row, nowUtc: effectiveNowUtc)))
                        }
                        .font(.system(size: 13, weight: .bold))
                        .foregroundColor(ThemeColors.textPrimary)

                        Text(subtitle(row, result: result))
                            .font(.system(size: 10))
                            .foregroundColor((row.isRunning || remoteRunningSession(row) != nil) ? ThemeColors.accent : ThemeColors.textMuted)

                        timelines(row, result: result, expanded: expanded, activeSession: activeIdx, toggleRow: toggleRow).padding(.top, 4)
                    }
                }
                .frame(height: isMultiDev ? 54 : 50)
                .contentShape(Rectangle())
                .clickableCursor()
                .onTapGesture { toggleRow() }
            }

            if expanded {
                SessionDialView(
                    appRow: row,
                    dayStartUtc: result.dayStartUtc,
                    dayEndUtc: result.dayEndUtc,
                    nowUtc: effectiveNowUtc,
                    isAllScope: state.showsDeviceSplit,
                    localDeviceId: state.localDeviceId,
                    hoveredSessionIndex: hoverBinding,
                    pinnedSessionIndex: pinBinding,
                    onOpenSettings: {
                        state.todayEditingAppId = row.appId
                    },
                    onOpenDetail: {
                        state.openAppDetail(appId: row.appId)
                    }
                )
                .padding(.bottom, 10)
            }
        }
        .padding(.horizontal, expanded || state.showsDeviceSplit ? 8 : 0)
        .background(RoundedRectangle(cornerRadius: 10).fill(expanded ? ThemeColors.surfaceActive : .clear))
    }

    @ViewBuilder
    private func timelines(_ row: TodayAppRow, result: TodayResult, expanded: Bool, activeSession: Int?, toggleRow: @escaping () -> Void) -> some View {
        let shown = RowDetails.shownSessions(row)
        let isMultiDev = state.showsDeviceSplit && (row.deviceSeconds?.count ?? 0) > 1
        if isMultiDev {
            VStack(spacing: 2) {
                strip(row.sessions.filter { state.isLocalDevice($0.deviceId) }, allShown: shown, result: result, color: ThemeColors.deviceA, height: 3, activeSession: activeSession, row: row, toggleRow: toggleRow)
                strip(row.sessions.filter { !state.isLocalDevice($0.deviceId) }, allShown: shown, result: result, color: ThemeColors.deviceB, height: 3, activeSession: activeSession, row: row, toggleRow: toggleRow)
            }
        } else {
            strip(row.sessions, allShown: shown, result: result, color: Tokens.appColor(row.name), height: 4, activeSession: activeSession, row: row, toggleRow: toggleRow)
        }
    }

    private func tipText(_ s: TodaySession) -> String {
        let end = s.isOpen ? "now" : Formatters.clock12(s.endUtc)
        return "\(Formatters.clock12(s.fullStartUtc)) – \(end) · \(Formatters.paddedHM(s.fullSeconds))"
    }

    /// Segment under x (with a few points of slop, as on Windows), nearest wins.
    private func segmentIndex(_ sessions: [TodaySession], at x: CGFloat, width: CGFloat, height: CGFloat, result: TodayResult) -> Int? {
        let day = CGFloat(max(1, result.dayEndUtc - result.dayStartUtc))
        var best: Int? = nil
        var bestGap = CGFloat.greatestFiniteMagnitude
        for (i, s) in sessions.enumerated() where s.endUtc > s.startUtc {
            let x0 = min(max(CGFloat(s.startUtc - result.dayStartUtc) / day, 0), 1) * width
            let x1 = max(x0 + height, min(max(CGFloat(s.endUtc - result.dayStartUtc) / day, 0), 1) * width)
            let gap = x < x0 ? x0 - x : (x > x1 ? x - x1 : 0)
            if gap <= 4 && gap < bestGap { best = i; bestGap = gap }
        }
        return best
    }

    private func strip(
        _ sessions: [TodaySession],
        allShown: [TodaySession],
        result: TodayResult,
        color: Color,
        height: CGFloat,
        activeSession: Int?,
        row: TodayAppRow,
        toggleRow: @escaping () -> Void
    ) -> some View {
        GeometryReader { geo in
            let day = CGFloat(max(1, result.dayEndUtc - result.dayStartUtc))
            ZStack(alignment: .leading) {
                RoundedRectangle(cornerRadius: 2).fill(ThemeColors.barBackground)
                ForEach(Array(sessions.enumerated()), id: \.offset) { _, s in
                    let shownIdx = allShown.firstIndex(of: s)
                    let isDim = activeSession != nil && shownIdx != activeSession
                    RoundedRectangle(cornerRadius: 2)
                        .fill(color)
                        .frame(width: max(height, geo.size.width * CGFloat(s.seconds) / day))
                        .offset(x: geo.size.width * CGFloat(max(0, s.startUtc - result.dayStartUtc)) / day)
                        .opacity(isDim ? 0.35 : 1.0)
                }
            }
            .frame(height: height)
            .frame(maxHeight: .infinity, alignment: .center)
            .padding(.vertical, 0)
            .contentShape(Rectangle())
            .clickableCursor()
            .onContinuousHover { phase in
                switch phase {
                case .active(let loc):
                    if let i = segmentIndex(sessions, at: loc.x, width: geo.size.width, height: height, result: result) {
                        let s = sessions[i]
                        hoveredSessions[row.appId] = allShown.firstIndex(of: s)
                        stripTip = StripTip(appId: row.appId, text: tipText(s), x: loc.x)
                    } else {
                        hoveredSessions[row.appId] = nil
                        if stripTip?.appId == row.appId { stripTip = nil }
                    }
                case .ended:
                    hoveredSessions[row.appId] = nil
                    if stripTip?.appId == row.appId { stripTip = nil }
                }
            }
            .onTapGesture(coordinateSpace: .local) { loc in
                // A click off the segments falls through to the row, which toggles it.
                guard let i = segmentIndex(sessions, at: loc.x, width: geo.size.width, height: height, result: result) else {
                    toggleRow()
                    return
                }
                let at = allShown.firstIndex(of: sessions[i])
                withAnimation(.easeInOut(duration: 0.18)) {
                    state.todayExpandedAppId = row.appId
                }
                pinnedSessions[row.appId] = (pinnedSessions[row.appId] == at) ? nil : at
            }
            .overlay(alignment: .topLeading) {
                if let tip = stripTip, tip.appId == row.appId {
                    Text(tip.text)
                        .font(.system(size: 10, weight: .medium))
                        .foregroundColor(ThemeColors.textPrimary)
                        .fixedSize()
                        .padding(.horizontal, 7)
                        .padding(.vertical, 3)
                        .background(RoundedRectangle(cornerRadius: 5).fill(ThemeColors.surface))
                        .overlay(RoundedRectangle(cornerRadius: 5).strokeBorder(ThemeColors.border, lineWidth: 1))
                        .offset(x: min(tip.x + 8, max(0, geo.size.width - 150)), y: -26)
                        .allowsHitTesting(false)
                }
            }
        }
        .frame(height: height + 8)
        .padding(.vertical, -4)
        .zIndex(1)
    }
}

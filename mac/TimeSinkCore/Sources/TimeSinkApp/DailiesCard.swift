import SwiftUI
import TimeSinkCore

// MARK: - Shared pieces

/// The Dailies logo, 12 x 12 pixels at 24 points: an exclamation mark while any are left, a check when all are done.
struct QuestMarker: View {
    var allDone = false

    static let left = [
        "....aaaa....", "...abbbbc...", "...abbbbc...", "...abbbbc...", "...abbbbc...", "....abbc....",
        "....abbc....", ".....bc.....", "............", "....abbc....", "....abbc....", ".....cc.....",
    ]
    static let done = [
        "............", "..........ab", ".........abb", "........abbc", "ab.....abbc.", "abb...abbc..",
        ".abb.abbc...", "..abbbbc....", "...abbc.....", "....bc......", "............", "............",
    ]

    var body: some View {
        // Light and dark tones come from the theme's own colour, so every accent and the light theme work.
        let base = allDone ? ThemeColors.accent : ThemeColors.warning
        let tones: [Character: Color] = ["a": base.mix(with: .white, by: 0.47, in: .device), "b": base, "c": base.mix(with: .black, by: 0.36, in: .device)]
        Canvas { ctx, size in
            let px = size.width / 12
            ctx.withCGContext { $0.setShouldAntialias(false) }
            for (y, row) in (allDone ? Self.done : Self.left).enumerated() {
                for (x, c) in row.enumerated() {
                    guard let tone = tones[c] else { continue }
                    ctx.fill(Path(CGRect(x: CGFloat(x) * px, y: CGFloat(y) * px, width: px, height: px)), with: .color(tone), style: FillStyle(antialiased: false))
                }
            }
        }
        .frame(width: 24, height: 24)
        .accessibilityHidden(true)
    }
}

/// A small chevron, check or sign drawn from the boards' paths.
struct StrokeMark: View {
    enum Kind { case right, up, down, check, minus, plus }
    let kind: Kind
    var color: Color = ThemeColors.textMuted

    var body: some View {
        let (box, points): (CGSize, [CGPoint]) = switch kind {
        case .right: (CGSize(width: 6, height: 9.5), [CGPoint(x: 1.3, y: 1.3), CGPoint(x: 4.7, y: 4.75), CGPoint(x: 1.3, y: 8.2)])
        case .up: (CGSize(width: 12, height: 8), [CGPoint(x: 1.5, y: 6.5), CGPoint(x: 6, y: 2), CGPoint(x: 10.5, y: 6.5)])
        case .down: (CGSize(width: 12, height: 8), [CGPoint(x: 1.5, y: 1.5), CGPoint(x: 6, y: 6), CGPoint(x: 10.5, y: 1.5)])
        case .check: (CGSize(width: 10, height: 10), [CGPoint(x: 1.7, y: 5.4), CGPoint(x: 4, y: 7.7), CGPoint(x: 8.3, y: 2.9)])
        case .minus, .plus: (CGSize(width: 12, height: 12), [CGPoint(x: 2, y: 6), CGPoint(x: 10, y: 6)])
        }
        Path { p in
            p.addLines(points)
            if kind == .plus { p.addLines([CGPoint(x: 6, y: 2), CGPoint(x: 6, y: 10)]) }
        }
            .stroke(color, style: StrokeStyle(lineWidth: kind == .right ? 1.5 : 1.7, lineCap: .round, lineJoin: .round))
            .frame(width: box.width, height: box.height)
            .accessibilityHidden(true)
    }
}

/// How a Daily reads on the card and on the Dailies screen.
@MainActor
enum DailyText {
    static func untilReset(_ d: Daily, _ now: Int64) -> String { ResetTime.countdown(d.nextResetUtc - now) }

    static func isUrgent(_ resetUtc: Int64, _ now: Int64) -> Bool { resetUtc - now < 3600 }

    /// "Not opened yet · resets 2:00 am", in the last hour "Not opened since 2:00 am yesterday", or how far a Play 10 minutes
    /// game is. The same texts as on Windows.
    static func left(_ d: Daily, _ now: Int64) -> String {
        if d.rule == .play10 && d.playingNow { return "Playing now · \(d.playedSeconds / 60) of 10 min" }
        if d.openedUtc == nil && isUrgent(d.nextResetUtc, now) {
            let today = LocalDays.dayNumber(of: now, timeZone: .current)
            let began = LocalDays.dayNumber(of: d.gameDayStartUtc, timeZone: .current)
            return "Not opened since \(Formatters.clock12(d.gameDayStartUtc))\(began < today ? " yesterday" : "")"
        }
        let start = d.rule == .play10 && d.openedUtc != nil ? "Played \(d.playedSeconds / 60) of 10 min" : "Not opened yet"
        return "\(start) · resets \(Formatters.clock12(d.nextResetUtc))"
    }

    static func setupTitle(_ games: [GameToSetUp]) -> String {
        games.count == 1 ? "Track dailies for \(games[0].name)?" : "Track dailies for \(games.count) gacha games?"
    }

    static func setupHint(_ games: [GameToSetUp]) -> String {
        games.count == 1 ? "Enter when it resets, in your own time."
            : "Enter when each one resets, in your own time. Leave one blank to skip it."
    }

    /// The other device's short name when the game was opened only there.
    static func otherDevice(_ d: Daily, _ state: AppState) -> String? {
        guard let id = d.deviceId, !state.isLocalDevice(id) else { return nil }
        return state.deviceDisplayName(id)
    }

    static func allDone(_ count: Int) -> String { count == 1 ? "1 daily done" : "All \(count) dailies done" }
    static func left(count: Int) -> String { count == 1 ? "1 daily left" : "\(count) dailies left" }
}

// MARK: - The card

/// Today's Dailies card. The countdowns follow the live clock; the state comes with every refresh.
struct DailiesCard: View {
    @ObservedObject var state: AppState

    static let shownRows = 4

    private var now: Int64 { state.liveNowUtc }

    var body: some View {
        let dailies = state.dailies
        let next = dailies.nextResetUtc ?? now
        let allDone = dailies.left.isEmpty
        let urgent = !allDone && DailyText.isUrgent(next, now)
        let folded = state.dailiesFolded

        VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: 8) {
                title(allDone ? DailyText.allDone(dailies.count) : DailyText.left(count: dailies.left.count),
                      note: allDone ? "Next reset \(Formatters.clock12(next))"
                          : urgent ? "Resets in \(ResetTime.countdown(next - now))"
                          : folded ? "Next reset in \(ResetTime.countdown(next - now))"
                          : "\(dailies.done.count) of \(dailies.count) done",
                      urgent: urgent, allDone: allDone)
                if !allDone { foldButton(folded) }
            }
            if !allDone && !folded {
                ForEach(dailies.left.prefix(Self.shownRows)) { row($0) }
                if dailies.left.count > Self.shownRows { more(dailies.left.count - Self.shownRows) }
                if !dailies.done.isEmpty { doneLine(dailies.done) }
            }
        }
        .padding(.horizontal, 12)
        .padding(.vertical, 8)
        .card(border: urgent ? ThemeColors.warning : ThemeColors.borderSubtle)
        .accessibilityElement(children: .contain)
        .accessibilityLabel("Dailies")
    }

    private func title(_ text: String, note: String, urgent: Bool, allDone: Bool) -> some View {
        Button(action: { state.openDailies() }) {
            HStack(spacing: 8) {
                QuestMarker(allDone: allDone)
                Text(text)
                    .font(.system(size: 12, weight: .bold))
                    .foregroundColor(ThemeColors.textPrimary)
                StrokeMark(kind: .right)
                Spacer(minLength: 4)
                Text(note)
                    .font(.system(size: 11))
                    .foregroundColor(urgent ? ThemeColors.warning : ThemeColors.textMuted)
            }
            .lineLimit(1)
            .frame(height: 24)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .clickableCursor()
        .accessibilityLabel("\(text), \(note)")
        .accessibilityHint("Opens the Dailies screen")
    }

    private func foldButton(_ folded: Bool) -> some View {
        let label = folded ? "Show dailies" : "Minimize dailies"
        return Button(action: { state.setDailiesFolded(!folded) }) {
            StrokeMark(kind: folded ? .down : .up, color: ThemeColors.textDim)
                .frame(width: 28, height: 28)
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .clickableCursor()
        .help(label)
        .accessibilityLabel(label)
        .padding(.vertical, -3)
        .padding(.trailing, -7)
    }

    private func row(_ d: Daily) -> some View {
        HStack(spacing: 10) {
            AppTile(name: d.name, png: state.iconCache.getCachedIcon(forAppId: d.appId), size: 26, fontSize: 13)
            VStack(alignment: .leading, spacing: 0) {
                Text(d.name)
                    .font(.system(size: 13, weight: .semibold))
                    .foregroundColor(ThemeColors.textPrimary)
                Text(DailyText.left(d, now))
                    .font(.system(size: 10))
                    .foregroundColor(d.playingNow ? ThemeColors.accent : ThemeColors.textMuted)
            }
            .lineLimit(1)
            Spacer(minLength: 4)
            Text(DailyText.untilReset(d, now))
                .font(.system(size: 13, weight: .semibold))
                .foregroundColor(DailyText.isUrgent(d.nextResetUtc, now) ? ThemeColors.warning : ThemeColors.textPrimary)
        }
        .dailiesDivider()
        .accessibilityElement(children: .combine)
    }

    private func more(_ count: Int) -> some View {
        Button(action: { state.openDailies() }) {
            Text("and \(count) more")
                .font(.system(size: 11))
                .foregroundColor(ThemeColors.textMuted)
                .frame(maxWidth: .infinity, alignment: .leading)
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .clickableCursor()
        .dailiesDivider()
    }

    private func doneLine(_ done: [Daily]) -> some View {
        let names = done.map { d in DailyText.otherDevice(d, state).map { "\(d.name) (\($0))" } ?? d.name }
        return HStack(alignment: .firstTextBaseline, spacing: 6) {
            StrokeMark(kind: .check, color: ThemeColors.accent)
            Text(names.joined(separator: ", "))
                .font(.system(size: 10))
                .foregroundColor(ThemeColors.textMuted)
                .fixedSize(horizontal: false, vertical: true)
        }
        .dailiesDivider()
        .accessibilityElement(children: .ignore)
        .accessibilityLabel("Done: \(names.joined(separator: ", "))")
    }
}

private extension View {
    /// A row of either card: a rule above it with even space around.
    func dailiesDivider(_ space: CGFloat = 7) -> some View {
        frame(maxWidth: .infinity, alignment: .leading)
            .padding(.top, space)
            .topRule()
            .padding(.top, space - 1)
    }
}

// MARK: - The setup card

/// Asks for the reset times of Gacha games that have none yet.
struct DailiesSetupCard: View {
    @ObservedObject var state: AppState
    let games: [GameToSetUp]
    @State private var texts: [Int64: String] = [:]

    private func text(_ g: GameToSetUp) -> String { (texts[g.appId] ?? "").trimmingCharacters(in: .whitespaces) }
    private func isInvalid(_ g: GameToSetUp) -> Bool { !text(g).isEmpty && ResetTime.parse(text(g)) == nil }

    var body: some View {
        let filled = games.filter { !text($0).isEmpty }
        let anyInvalid = games.contains(where: isInvalid)
        let ready = !filled.isEmpty && !anyInvalid

        VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: 8) {
                QuestMarker()
                Text(DailyText.setupTitle(games))
                    .font(.system(size: 12, weight: .bold))
                    .foregroundColor(ThemeColors.textPrimary)
            }
            Text(anyInvalid ? "Type a time like \(ResetTime.format(180))" : DailyText.setupHint(games))
                .font(.system(size: 11))
                .foregroundColor(anyInvalid ? ThemeColors.warning : ThemeColors.textMuted)
                .fixedSize(horizontal: false, vertical: true)
                .padding(.top, 3)

            ForEach(games) { game in
                HStack(spacing: 10) {
                    AppTile(name: game.name, png: state.iconCache.getCachedIcon(forAppId: game.appId), size: 26, fontSize: 13)
                    Text(game.name)
                        .font(.system(size: 13, weight: .semibold))
                        .foregroundColor(ThemeColors.textPrimary)
                        .lineLimit(1)
                    Spacer(minLength: 4)
                    TextField("", text: Binding(get: { texts[game.appId] ?? "" }, set: { texts[game.appId] = $0 }))
                        .textFieldStyle(.plain)
                        .font(.system(size: 12, weight: .semibold))
                        .foregroundColor(ThemeColors.textPrimary)
                        .multilineTextAlignment(.center)
                        .frame(width: 78, height: 28)
                        .overlay {
                            // A prompt with its own colour would lose the centring.
                            if (texts[game.appId] ?? "").isEmpty {
                                Text("Set time").font(.system(size: 12, weight: .semibold)).foregroundColor(ThemeColors.textMuted).allowsHitTesting(false)
                            }
                        }
                        .background(RoundedRectangle(cornerRadius: 8).fill(ThemeColors.background))
                        .overlay(RoundedRectangle(cornerRadius: 8).strokeBorder(isInvalid(game) ? ThemeColors.warning : ThemeColors.border, lineWidth: 1))
                        .accessibilityLabel("Reset time for \(game.name)")
                }
                .dailiesDivider(6)
            }

            HStack(spacing: 6) {
                Spacer()
                Button(action: { state.skipDailies(games.map(\.appId)) }) {
                    Text("Not now")
                        .font(.system(size: 11))
                        .foregroundColor(ThemeColors.textMuted)
                        .padding(.horizontal, 8)
                        .frame(height: 28)
                        .overlay(RoundedRectangle(cornerRadius: 8).strokeBorder(ThemeColors.border, lineWidth: 1))
                        .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                .clickableCursor()
                Button(action: track) {
                    Text("Track dailies")
                        .font(.system(size: 11, weight: .bold))
                        .foregroundColor(ready ? ThemeColors.onAccent : ThemeColors.textMuted)
                        .padding(.horizontal, 12)
                        .frame(height: 28)
                        .background(RoundedRectangle(cornerRadius: 8).fill(ready ? ThemeColors.accent : ThemeColors.surfaceRaised))
                        .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                .disabled(!ready)
                .clickableCursor(ready)
            }
            .dailiesDivider(7)
        }
        .padding(.horizontal, 12)
        .padding(.vertical, 10)
        .card()
        .accessibilityElement(children: .contain)
        .accessibilityLabel("Set up dailies")
    }

    private func track() {
        var times: [Int64: Int] = [:]
        for g in games { times[g.appId] = ResetTime.parse(text(g)) }
        let blank = games.filter { text($0).isEmpty }.map(\.appId)
        state.setUpDailies(times: times, skipping: blank)
    }
}

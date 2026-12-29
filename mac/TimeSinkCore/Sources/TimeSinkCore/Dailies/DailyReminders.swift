import Foundation

/// A dailies notification to show.
public struct DailyNotice: Sendable, Equatable {
    public let title: String
    public let body: String

    public init(title: String, body: String) {
        self.title = title
        self.body = body
    }
}

/// What one reminder check found: the notification to show now, if any, and the line for the menu bar tooltip (nil without Dailies, or when they are off).
public struct DailyCheck: Sendable, Equatable {
    public let notice: DailyNotice?
    public let status: String?
}

/// Decides which dailies notification is due: the Evening reminder or the Last call. Pure logic over the database and a supplied
/// "now"; the app only shows what `check` returns. What was already shown is remembered in `dailies.sent`, so a restart repeats nothing.
/// - Evening: the latest evening time at or before now, for the Dailies left that were already in their current Game day at that
///   time. A missed one therefore expires game by game as each resets. A game set up or changed after that time waits for the
///   next evening: the user was just looking at it.
/// - Last call: a Daily left within the chosen hours of its reset, once per game per Game day.
/// - Never opened: a game without a single Session on any device gets no reminder of either kind until it has been opened once.
/// - Late: more than `lateSeconds` past its time. With `dailies.remindLater` off it is marked sent and not shown.
/// - One check shows one notification at most. When both are due the last call wins, unless the evening one lists other games
///   too; then one evening notification covers all of them. Both are marked sent.
public final class DailyReminders {
    public static let lateSeconds: Int64 = 300

    /// What a Windows balloon holds, in UTF-16 units. Used on both platforms, so they show the same text.
    public static let maxTitle = 63, maxBody = 255

    private let db: SQLiteDatabase
    private let zone: TimeZone
    private let clock: (Int64) -> String

    /// - Parameter clock: How a UTC instant is written as a clock time, in the user's format.
    public init(db: SQLiteDatabase, zone: TimeZone, clock: @escaping (Int64) -> String) {
        self.db = db
        self.zone = zone
        self.clock = clock
    }

    public func check(now: Date) throws -> DailyCheck {
        let settings = ReminderSettings(db: db)
        guard settings.enabled else { return DailyCheck(notice: nil, status: nil) }
        let dailies = try DailiesQuery.run(db: db, now: now, zone: zone, days: 1)
        guard dailies.count > 0 else { return DailyCheck(notice: nil, status: nil) }
        return DailyCheck(notice: due(dailies, settings, now: Int64(now.timeIntervalSince1970.rounded(.down))), status: status(dailies))
    }

    private func due(_ dailies: DailiesResult, _ settings: ReminderSettings, now: Int64) -> DailyNotice? {
        let stored = DailySettings.text(db, SettingKeys.dailiesSent) ?? ""
        let sent = Set(stored.split(separator: "|").map(String.init))
        var keep: Set<String> = []

        let left = dailies.left.filter(\.everOpened)
        var evening: [Daily] = []
        if let minute = settings.eveningMinute {
            let at = latestEvening(minute, now: now)
            let token = "E:\(at)"
            if !sent.contains(token) {
                evening = left.filter { $0.gameDayStartUtc <= at && $0.changedUtc <= at }
                if !evening.isEmpty { keep.insert(token) }
                if now - at > Self.lateSeconds && !settings.remindLater { evening = [] }
            }
        }

        // What was sent stays remembered while it could still be asked about, also when its setting is changed and changed back:
        // a last call until that Game day ends, an evening for two days.
        for token in sent {
            if let at = token.split(separator: ":").last.flatMap({ Int64($0) }), at > (token.hasPrefix("L:") ? now : now - 2 * 86400) {
                keep.insert(token)
            }
        }
        var last: [Daily] = []
        if settings.lastCallHours > 0 {
            for d in left {
                let at = d.nextResetUtc - Int64(settings.lastCallHours) * 3600
                guard now >= at, keep.insert("L:\(d.appId):\(d.nextResetUtc)").inserted else { continue }
                if now - at <= Self.lateSeconds || settings.remindLater { last.append(d) }
            }
        }

        let text = keep.sorted().joined(separator: "|")
        if text != stored { DailySettings.set(db, SettingKeys.dailiesSent, text) }

        if evening.contains(where: { !last.contains($0) }) {
            return eveningNotice(DailiesQuery.sortedByReset(evening + last.filter { !evening.contains($0) }))
        }
        return last.isEmpty ? nil : lastCallNotice(DailiesQuery.sortedByReset(last), now: now)
    }

    /// The latest instant at or before now at which the wall clock showed `minute`.
    private func latestEvening(_ minute: Int, now: Int64) -> Int64 {
        let today = LocalDays.dayNumber(of: now, timeZone: zone)
        let at = LocalDays.atTime(dayNumber: today, minute: minute, timeZone: zone)
        return at <= now ? at : LocalDays.atTime(dayNumber: today - 1, minute: minute, timeZone: zone)
    }

    // MARK: - Text

    private func eveningNotice(_ games: [Daily]) -> DailyNotice {
        games.count == 1
            ? DailyNotice(title: "1 daily left", body: "\(games[0].name) resets at \(clock(games[0].nextResetUtc)).")
            : DailyNotice(title: "\(games.count) dailies left", body: list(games))
    }

    private func lastCallNotice(_ games: [Daily], now: Int64) -> DailyNotice {
        if games.count > 1 { return DailyNotice(title: "\(games.count) dailies reset soon", body: list(games)) }
        let g = games[0]
        let rest = " resets in \(ResetTime.countdown(g.nextResetUtc - now))"
        var name = g.name
        if (name + rest).utf16.count > Self.maxTitle {
            while (name + "\u{2026}" + rest).utf16.count > Self.maxTitle { name.removeLast() }
            while name.last?.isWhitespace == true { name.removeLast() }
            name += "\u{2026}"
        }
        return DailyNotice(title: name + rest, body: g.rule == .play10
            ? "You haven't played 10 minutes since the last reset."
            : "You haven't opened it since the last reset.")
    }

    /// "Resets: Blue Archive 02:00, Honkai: Star Rail 03:00." Games that do not fit are counted instead ("and 3 more"); a name is never cut.
    private func list(_ games: [Daily]) -> String {
        let parts = games.map { "\($0.name) \(clock($0.nextResetUtc))" }
        for shown in stride(from: parts.count, to: 0, by: -1) {
            let text = "Resets: " + parts.prefix(shown).joined(separator: ", ")
                + (shown < parts.count ? " and \(parts.count - shown) more." : ".")
            if text.utf16.count <= Self.maxBody { return text }
        }
        return "The first resets at \(clock(games[0].nextResetUtc))."
    }

    /// The tooltip's second line: "2 dailies left, next reset 02:00".
    public func status(_ dailies: DailiesResult) -> String {
        let start: String
        switch (dailies.left.count, dailies.count) {
        case (1, _): start = "1 daily left"
        case (2..., _): start = "\(dailies.left.count) dailies left"
        case (_, 1): start = "1 daily done"
        default: start = "All \(dailies.count) dailies done"
        }
        return start + ", next reset \(clock(dailies.nextResetUtc ?? 0))"
    }

    // MARK: - The next one, for the Dailies screen

    /// When the next reminder would come if nothing more were played: a game done now is left again after its reset. Nil when
    /// reminders or dailies are off, without Dailies, and when no game has been opened yet.
    public static func next(_ dailies: DailiesResult, settings: ReminderSettings, now: Date, zone: TimeZone) -> Int64? {
        guard settings.enabled else { return nil }
        let nowUtc = Int64(now.timeIntervalSince1970.rounded(.down))
        let left = dailies.left.filter(\.everOpened), all = left + dailies.done
        var offers: [Int64] = []

        if let minute = settings.eveningMinute {
            let today = LocalDays.dayNumber(of: nowUtc, timeZone: zone)
            // The first evening with a Daily left: one left now until its reset, or any that has reset by then.
            for i in 0...2 {
                let at = LocalDays.atTime(dayNumber: today + Int64(i), minute: minute, timeZone: zone)
                if at > nowUtc, left.contains(where: { at < $0.nextResetUtc }) || all.contains(where: { at >= $0.nextResetUtc }) {
                    offers.append(at)
                    break
                }
            }
        }
        if settings.lastCallHours > 0 {
            let before = Int64(settings.lastCallHours) * 3600
            for d in all {
                let call = d.nextResetUtc - before
                offers.append(!d.done && call > nowUtc ? call : ResetTime.next(d.resetMinute, nowUtc: d.nextResetUtc, zone: zone) - before)
            }
        }
        return offers.filter { $0 > nowUtc }.min()
    }
}

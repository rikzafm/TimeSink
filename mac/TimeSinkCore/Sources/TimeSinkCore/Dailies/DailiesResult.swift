import Foundation

/// One Game day in a Daily's history. `blank` days ended before the app was added; the current Game day is `currentLeft` or `currentDone`.
public enum DailyCell: String, Sendable, Equatable {
    case blank, missed, done, currentLeft, currentDone
}

/// One Daily as it stands now. `appId` is the Main app. `playedSeconds` is the time open inside the current Game day, overlaps
/// counted once. `openedUtc` and `deviceId` are the start and Device of the first Session that touches the current Game day, or
/// nil when none does: this Device's first Session if it has one, so another Device is named only when the game was opened
/// nowhere else. `openedUtc` lies before the Daily reset when the game was left open across it. `everOpened` is false until the
/// game has its first Session on any Device, and `changedUtc` is when its Daily was set up or last changed; the reminders go by
/// both. `cells` are the last Game days, oldest first, the current one last.
public struct Daily: Sendable, Equatable, Identifiable {
    public let appId: Int64
    public let name: String
    public let rule: DoneRule
    public let done: Bool
    public let playingNow: Bool
    public let playedSeconds: Int64
    public let openedUtc: Int64?
    public let deviceId: String?
    public let gameDayStartUtc: Int64
    public let nextResetUtc: Int64
    public let resetMinute: Int
    public let everOpened: Bool
    public let changedUtc: Int64
    public let cells: [DailyCell]

    public var id: Int64 { appId }
}

/// Every Daily: those left by soonest reset then name, those done by name.
public struct DailiesResult: Sendable, Equatable {
    public let left: [Daily]
    public let done: [Daily]

    public init(left: [Daily] = [], done: [Daily] = []) {
        self.left = left
        self.done = done
    }

    public var all: [Daily] { left + done }
    public var count: Int { left.count + done.count }

    /// The soonest reset among the Dailies left, or among all of them when none are left; nil without Dailies.
    public var nextResetUtc: Int64? { (left.isEmpty ? done : left).map(\.nextResetUtc).min() }
}

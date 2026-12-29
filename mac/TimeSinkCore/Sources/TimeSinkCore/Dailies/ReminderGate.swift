import Foundation

/// When the reminder check may run. After waking or starting it waits, so sync can first read a file that says a game was
/// already done on the other device. While the Mac sleeps it stays shut: macOS wakes apps for moments with the display off,
/// and a reminder shown then would be missed.
public struct ReminderGate: Sendable {
    public static let syncGrace: TimeInterval = 30
    public static let plainGrace: TimeInterval = 5

    private var asleep = false
    private var openAt = Date.distantPast

    public init() {}

    public mutating func slept() { asleep = true }

    /// - Returns: How long the gate stays shut.
    @discardableResult
    public mutating func woke(now: Date, syncs: Bool) -> TimeInterval {
        let grace = syncs ? Self.syncGrace : Self.plainGrace
        asleep = false
        openAt = now.addingTimeInterval(grace)
        return grace
    }

    /// - Parameter displayOn: Tells a real wake whose notification never came (a cancelled sleep) from a moment of background work.
    public mutating func isOpen(now: Date, displayOn: Bool, syncs: Bool) -> Bool {
        if asleep {
            if displayOn { woke(now: now, syncs: syncs) }
            return false
        }
        // The clock may have been set back since.
        return now >= openAt || openAt.timeIntervalSince(now) > Self.syncGrace
    }
}

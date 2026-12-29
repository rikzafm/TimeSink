import Foundation

/// The Done rule: what makes a Daily done.
public enum DoneRule: String, Sendable, Codable, CaseIterable {
    /// The game was open at any moment of the Game day.
    case open
    /// The game was open for `playSeconds` of the Game day.
    case play10

    public static let playSeconds: Int64 = 600
}

/// What the user stored about a game's Daily. `resetMinute` is the Daily reset in local minutes after midnight (0 to 1439), nil until one is set.
public struct DailySetup: Sendable, Equatable {
    public var enabled: Bool
    public var resetMinute: Int?
    public var rule: DoneRule

    public init(enabled: Bool = true, resetMinute: Int?, rule: DoneRule = .open) {
        self.enabled = enabled
        self.resetMinute = resetMinute
        self.rule = rule
    }
}

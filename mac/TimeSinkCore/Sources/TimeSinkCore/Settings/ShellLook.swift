import Foundation

/// How the top of Today is arranged (setting `ui.todayLayout`). Stored by name, the same names as on Windows.
public enum TodayLayout: String, CaseIterable, Sendable {
    /// Total, boxed hourly chart, three tiles.
    case classic = "Classic"
    /// The chart without its box, the tiles as one line.
    case tidy = "Tidy"
    /// The total on the left, a half-width chart on the right.
    case sideBySide = "SideBySide"
    /// One slim 24-hour bar; the hourly chart opens under it.
    case timeline = "Timeline"

    public static func parse(_ stored: String?) -> TodayLayout { stored.flatMap(Self.init) ?? .classic }

    public var label: String { self == .sideBySide ? "Side by side" : rawValue }

    public var about: String {
        switch self {
        case .classic: return "Boxed chart and three tiles"
        case .tidy: return "Same order, without the boxes"
        case .sideBySide: return "Total on the left, chart on the right"
        case .timeline: return "One slim bar, with room for more apps"
        }
    }
}

/// What stands above every tab (setting `ui.header`).
public enum HeaderStyle: String, CaseIterable, Sendable {
    /// The title and the buttons, with the tabs under them.
    case twoRows = "TwoRows"
    /// Tabs and buttons on one row; the title moves to the footer.
    case oneRow = "OneRow"

    public static func parse(_ stored: String?) -> HeaderStyle { stored.flatMap(Self.init) ?? .twoRows }

    public var label: String { self == .twoRows ? "Two rows" : "One row" }
    public var about: String { self == .twoRows ? "Title above the tabs" : "Tabs and buttons together, title at the bottom" }
}

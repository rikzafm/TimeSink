namespace TimeSink.Core.Theming;

/// <summary>How the top of Today is arranged (setting <c>ui.todayLayout</c>). Stored by name, the same names as on the Mac.</summary>
public enum TodayLayout
{
    /// <summary>Total, boxed hourly chart, three tiles.</summary>
    Classic,

    /// <summary>The chart without its box, the tiles as one line.</summary>
    Tidy,

    /// <summary>The total on the left, a half-width chart on the right.</summary>
    SideBySide,

    /// <summary>One slim 24-hour bar; the hourly chart opens under it.</summary>
    Timeline,
}

/// <summary>What stands above every tab (setting <c>ui.header</c>).</summary>
public enum HeaderStyle
{
    /// <summary>The title and the buttons, with the tabs under them.</summary>
    TwoRows,

    /// <summary>Tabs and buttons on one row; the title moves to the footer.</summary>
    OneRow,
}

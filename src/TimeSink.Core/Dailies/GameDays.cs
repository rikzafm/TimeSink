using TimeSink.Core.Usage;

namespace TimeSink.Core.Dailies;

/// <summary>One Game day of an app: from the Daily reset at <c>Start</c> up to, not including, the next one at <c>End</c>.</summary>
internal readonly record struct GameDay(long Start, long End);

/// <summary>Finds an app's Game days. The reset is a wall-clock time placed by <see cref="LocalDays.AtTime"/>, so a Game day may last 23 or 25 hours.</summary>
internal static class GameDays
{
    /// <summary>The <paramref name="count"/> Game days up to the current one, oldest first. The current one starts at the latest reset at or before now.</summary>
    public static List<GameDay> Last(int count, long nowUtc, int resetMinute, TimeZoneInfo zone)
    {
        var time = TimeSpan.FromMinutes(resetMinute);
        var date = LocalDays.DateOf(nowUtc, zone).AddDays(1);
        var end = LocalDays.AtTime(date, time, zone);
        var days = new List<GameDay>(count);
        while (days.Count < count)
        {
            date = date.AddDays(-1);
            var start = LocalDays.AtTime(date, time, zone);
            // Two dates give the same instant when the zone skipped a whole date: that is no Game day.
            if (start <= nowUtc && start < end) days.Add(new GameDay(start, end));
            end = start;
        }
        days.Reverse();
        return days;
    }
}

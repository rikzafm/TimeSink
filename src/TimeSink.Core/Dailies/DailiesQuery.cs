using Microsoft.Data.Sqlite;
using TimeSink.Core.Apps;
using TimeSink.Core.Usage;

namespace TimeSink.Core.Dailies;

/// <summary>
/// Which Dailies are left and which are done, worked out from the Sessions every time: nothing about done is stored, so a new
/// reset time or Done rule also changes the history. Sessions of the whole group count, from every Device; the Device scope,
/// the Games filter and the day a view shows change nothing here.
/// </summary>
public static class DailiesQuery
{
    /// <summary>The Game days in a Daily's <see cref="Daily.Cells"/>, the current one included.</summary>
    public const int HistoryDays = 7;

    /// <summary>Runs over the context's database, for a view. Only its instant, zone and running apps are used.</summary>
    public static DailiesResult Run(UsageContext context)
    {
        using var c = UsageDb.OpenReadOnly(context.DbPath ?? throw new ArgumentException("The context has no database.", nameof(context)));
        return Run(c, context.Now, context.Zone, context.Running);
    }

    /// <param name="days">How many Game days to read: 1 reads no Session older than the earliest current Game day, for a check that needs no history.</param>
    internal static DailiesResult Run(SqliteConnection c, DateTimeOffset now, TimeZoneInfo zone, IReadOnlyCollection<long>? running = null, int days = HistoryDays)
    {
        var nowUtc = now.ToUnixTimeSeconds();
        var apps = DailyStore.Groups(c);
        var tracked = DailyStore.LoadRows(c, apps)
            .Where(d => d.Value.Setup is { Enabled: true, ResetMinute: not null } && UsageRank.KindOf(apps, d.Key) == AppKind.Gacha)
            .Select(d => (Group: d.Key, Row: d.Value, Days: GameDays.Last(days, nowUtc, d.Value.Setup.ResetMinute!.Value, zone)))
            .ToList();
        if (tracked.Count == 0) return new DailiesResult([], []);

        var segments = UsageLoader.LoadSegments(c, tracked.Min(t => t.Days[0].Start), nowUtc, apps, running).ToLookup(s => s.Group);
        var opened = EverOpened(c, nowUtc).Select(apps.GroupOf).ToHashSet();
        var localDevice = new SqliteUsageSource(c).LocalDeviceId;
        var dailies = tracked.Select(t => Build(apps, t.Group, t.Row, opened.Contains(t.Group), t.Days, segments[t.Group].ToList(), localDevice)).ToList();
        return new DailiesResult(
            dailies.Where(d => !d.Done).OrderBy(d => d.NextResetUtc).ThenBy(d => d.Name, UsageRank.ByName).ToList(),
            dailies.Where(d => d.Done).OrderBy(d => d.Name, UsageRank.ByName).ToList());
    }

    /// <summary>The apps with a Session at all, however old. One look into the index per app, not a read of the Sessions.</summary>
    private static List<long> EverOpened(SqliteConnection c, long nowUtc)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id FROM apps WHERE EXISTS (SELECT 1 FROM sessions WHERE app_id = apps.id AND start_utc <= $now)";
        cmd.Parameters.AddWithValue("$now", nowUtc);
        using var r = cmd.ExecuteReader();
        var ids = new List<long>();
        while (r.Read()) ids.Add(r.GetInt64(0));
        return ids;
    }

    private static Daily Build(AppGroups apps, long group, DailyStore.Row row, bool everOpened, List<GameDay> days, List<UsageSeg> segments, string? localDevice)
    {
        // Runs keep Devices apart because usage adds across them (decision 168). A Daily counts an overlap once wherever it is.
        var runs = UsageDays.Runs(segments.Select(s => s with { DeviceId = "" }));
        var rule = row.Setup.Rule;
        long Played(GameDay day) => runs.Sum(r => UsageDays.Overlap(r, day.Start, day.End));
        bool IsDone(GameDay day) => rule == DoneRule.Play10 ? Played(day) >= DoneRules.PlaySeconds : segments.Any(s => Touches(s, day));

        var today = days[^1];
        var done = IsDone(today);
        var added = apps.Members(group).Min(a => a.AddedUtc);
        var cells = days.SkipLast(1)
            .Select(d => d.End <= added ? DailyCell.Blank : IsDone(d) ? DailyCell.Done : DailyCell.Missed)
            .Append(done ? DailyCell.CurrentDone : DailyCell.CurrentLeft).ToList();

        var opened = segments.Where(s => Touches(s, today))
            .OrderBy(s => !string.Equals(s.DeviceId, localDevice, StringComparison.OrdinalIgnoreCase)).ThenBy(s => s.Start)
            .Cast<UsageSeg?>().FirstOrDefault();
        return new Daily(group, UsageRank.NameOf(apps, group), rule, done, segments.Any(s => s.Open), Played(today),
            opened?.Start, opened?.DeviceId, today.Start, today.End, row.Setup.ResetMinute!.Value, everOpened, row.UpdatedUtc, cells);
    }

    /// <summary>
    /// Whether the game was open at any moment of <paramref name="day"/>. A Session still open at the reset itself touches the
    /// new Game day at once, before it has any time in it; one that ended at the reset does not.
    /// </summary>
    private static bool Touches(UsageSeg s, GameDay day) =>
        s.Start < day.End && (s.End > day.Start || s.Start >= day.Start || (s.Open && s.End == day.Start));
}

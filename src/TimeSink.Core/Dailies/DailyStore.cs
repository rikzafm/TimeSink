using Microsoft.Data.Sqlite;
using TimeSink.Core.Apps;
using TimeSink.Core.Data;
using TimeSink.Core.Devices;

namespace TimeSink.Core.Dailies;

/// <summary>
/// Reads and writes <c>app_dailies</c>. A row belongs to one app but speaks for its whole group: the newest row among the
/// members wins (then the Main app's), and a write always goes to the Main app. So merging, unmerging and "make main" need
/// not move rows. The UI writes; the Agent only reads. Like <see cref="AppLibrary"/> the UI's calls open their own short
/// connection and never migrate.
/// </summary>
public static class DailyStore
{
    /// <summary>What is stored for the group <paramref name="appId"/> counts under, or null when its Daily was never set up.</summary>
    public static DailySetup? Get(string dbPath, long appId)
    {
        using var c = Open(dbPath, SqliteOpenMode.ReadOnly);
        var apps = Groups(c);
        // A Retired app is in no group here: it answers for itself.
        return apps.ContainsKey(appId) ? Load(c, apps).GetValueOrDefault(apps.GroupOf(appId)) : Rows(c).GetValueOrDefault(appId)?.Setup;
    }

    /// <summary>
    /// Stores the Daily of the group <paramref name="appId"/> counts under, on its Main app, as changed at <paramref name="nowUtc"/>.
    /// The stored time is always later than any the group had: two changes in one second must differ, or another device that
    /// read the first would ignore the second, and a change made here must win over one from a device whose clock runs ahead.
    /// </summary>
    public static void Save(string dbPath, long appId, DailySetup setup, long nowUtc)
    {
        if (setup.ResetMinute is < 0 or > 1439) throw new ArgumentOutOfRangeException(nameof(setup), setup.ResetMinute, "A Daily reset is 0 to 1439 minutes after midnight.");
        using var c = Open(dbPath, SqliteOpenMode.ReadWrite);
        using var tx = c.BeginTransaction();
        var apps = Groups(c);
        var main = apps.GroupOf(appId);
        var newest = Rows(c).Where(r => r.Key == main || apps.GroupOf(r.Key) == main).Select(r => r.Value.UpdatedUtc).DefaultIfEmpty(-1).Max();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            INSERT INTO app_dailies (app_id, enabled, reset_minute, done_rule, updated_utc) VALUES ($a, $e, $m, $r, $t)
            ON CONFLICT(app_id) DO UPDATE SET enabled = excluded.enabled, reset_minute = excluded.reset_minute,
                done_rule = excluded.done_rule, updated_utc = excluded.updated_utc
            """;
        cmd.Parameters.AddWithValue("$a", main);
        cmd.Parameters.AddWithValue("$e", setup.Enabled ? 1 : 0);
        cmd.Parameters.AddWithValue("$m", setup.ResetMinute is { } m ? m : DBNull.Value);
        cmd.Parameters.AddWithValue("$r", DoneRules.Sql(setup.Rule));
        cmd.Parameters.AddWithValue("$t", Math.Max(nowUtc, newest + 1));
        cmd.ExecuteNonQuery();
        tx.Commit();
    }

    /// <summary>The apps a Daily is read over: tracked ones, from every device whatever the Device scope shows.</summary>
    internal static AppGroups Groups(SqliteConnection c) => AppGroups.Load(c, deviceScope: DeviceScope.All);

    /// <summary>The effective setup of every group in <paramref name="apps"/> that has a stored row, by group.</summary>
    internal static Dictionary<long, DailySetup> Load(SqliteConnection c, AppGroups apps) => LoadRows(c, apps).ToDictionary(g => g.Key, g => g.Value.Setup);

    /// <summary><see cref="Load"/> with the time each setup was last changed.</summary>
    internal static Dictionary<long, Row> LoadRows(SqliteConnection c, AppGroups apps) =>
        Rows(c).Where(r => apps.ContainsKey(r.Key))
            .GroupBy(r => apps.GroupOf(r.Key))
            .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.Value.UpdatedUtc).ThenBy(r => r.Key != g.Key).ThenBy(r => r.Key).First().Value);

    internal sealed record Row(DailySetup Setup, long UpdatedUtc);

    private static Dictionary<long, Row> Rows(SqliteConnection c)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT app_id, enabled, reset_minute, done_rule, updated_utc FROM app_dailies";
        using var r = cmd.ExecuteReader();
        var rows = new Dictionary<long, Row>();
        while (r.Read())
            rows[r.GetInt64(0)] = new Row(new DailySetup(r.GetInt64(1) != 0, r.IsDBNull(2) ? null : r.GetInt32(2), DoneRules.Parse(r.GetString(3))), r.GetInt64(4));
        return rows;
    }

    private static SqliteConnection Open(string dbPath, SqliteOpenMode mode)
    {
        var c = Db.CreateConnection(dbPath, mode);
        using var p = c.CreateCommand();
        p.CommandText = "PRAGMA busy_timeout=5000; PRAGMA foreign_keys=ON;";
        p.ExecuteNonQuery();
        return c;
    }
}

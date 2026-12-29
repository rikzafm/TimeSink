using TimeSink.Core.Apps;
using TimeSink.Core.Dailies;
using TimeSink.Core.Data;

namespace TimeSink.Tests.Tracking;

/// <summary>Runs one case of <c>shared/fixtures/dailies.json</c> against a real database (the format is in the fixtures README).</summary>
internal static class DailiesFixture
{
    public static void Run(DailiesDocument doc, string caseName)
    {
        var c = doc.Cases.Single(x => x.Name == caseName);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(c.TimeZoneId ?? doc.TimeZoneId);
        using var rig = new Backup.BackupTestRig();
        using var db = rig.Open(Seed(rig, doc, c.Apps, c.Dailies, c.Sessions));

        var result = DailiesQuery.Run(db, c.Now, zone);

        result.NextResetUtc.Should().Be(c.Expected.NextReset?.ToUnixTimeSeconds());
        result.Left.Should().NotContain(d => d.Done);
        result.Done.Should().NotContain(d => !d.Done);
        result.Left.Select(Seen).Should().Equal(c.Expected.Left.Select(Wanted));
        result.Done.Select(Seen).Should().Equal(c.Expected.Done.Select(Wanted));

        // The reminder check asks for the current Game day alone: everything but the history must come out the same.
        var brief = DailiesQuery.Run(db, c.Now, zone, days: 1);
        brief.Left.Concat(brief.Done).Select(d => Seen(d) with { Cells = "" }).Should().Equal(result.Left.Concat(result.Done).Select(d => Seen(d) with { Cells = "" }));
    }

    /// <summary>Runs the checks of one reminder case in order. Each uses a fresh <see cref="DailyReminders"/>, as after a restart, so only the database remembers.</summary>
    public static void RunReminders(DailiesDocument doc, string caseName)
    {
        var c = doc.ReminderCases.Single(x => x.Name == caseName);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(c.TimeZoneId ?? doc.TimeZoneId);
        using var rig = new Backup.BackupTestRig();
        var path = Seed(rig, doc, c.Apps, c.Dailies, c.Sessions);
        using var db = Db.Open(path);
        db.SetSetting("dailies.enabled", c.Settings.Enabled ? "true" : "false");
        db.SetSetting("dailies.evening", c.Settings.Evening);
        db.SetSetting("dailies.lastCall", c.Settings.LastCall.ToString());
        db.SetSetting("dailies.remindLater", c.Settings.RemindLater ? "true" : "false");
        foreach (var step in c.Checks)
        {
            var check = new DailyReminders(db, zone, t => TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(t), zone).ToString("HH:mm")).Check(step.Now);
            var at = $"at {step.Now:O}";
            check.Notice?.Title.Should().Be(step.Notice?.Title, at);
            check.Notice?.Body.Should().Be(step.Notice?.Body, at);
            (check.Notice is null).Should().Be(step.Notice is null, at);
            check.Status.Should().Be(step.Status, at);
            DailyReminders.Next(path, DailiesQuery.Run(db.Connection, step.Now, zone), step.Now, zone).Should().Be(step.Next?.ToUnixTimeSeconds(), at);
        }
    }

    private static string Seed(Backup.BackupTestRig rig, DailiesDocument doc, List<DailiesApp> apps, List<DailiesRow> dailies, List<DailiesSession> sessions)
    {
        var path = rig.NewDb("dailies.db");
        using var db = rig.Open(path);
        void Exec(string sql, params (string, object)[] args) => Backup.BackupTestRig.Exec(db, sql, args);

        var local = doc.Devices.Single(d => d.IsLocal).Id;
        Exec("PRAGMA foreign_keys = OFF; DELETE FROM devices;");
        foreach (var d in doc.Devices)
            Exec("INSERT INTO devices (device_id, name, platform, is_local, first_seen_utc) VALUES ($i, $n, $p, $l, '')",
                ("$i", d.Id), ("$n", d.Name), ("$p", d.Platform), ("$l", d.IsLocal ? 1 : 0));
        Exec("UPDATE settings SET value = $i WHERE key = 'device.id'; PRAGMA foreign_keys = ON;", ("$i", local));

        foreach (var a in apps)
            Exec("INSERT INTO apps (id, exe_path, display_name, added_utc, device_id, kind, state) VALUES ($i, $p, $n, $a, $d, $k, $s)",
                ("$i", a.Id), ("$p", $@"c:\games\{a.Id}.exe"), ("$n", a.Name), ("$a", a.Added.ToUnixTimeSeconds()), ("$d", a.Device ?? local),
                ("$k", (int)Enum.Parse<AppKind>(a.Kind)), ("$s", a.Retired ? "retired" : "tracked"));
        foreach (var a in apps.Where(a => a.MainId is not null))
            Exec("UPDATE apps SET canonical_id = $m WHERE id = $i", ("$m", a.MainId!.Value), ("$i", a.Id));
        foreach (var d in dailies)
            Exec("INSERT INTO app_dailies (app_id, enabled, reset_minute, done_rule, updated_utc) VALUES ($a, $e, $m, $r, $u)",
                ("$a", d.App), ("$e", d.Enabled ? 1 : 0), ("$m", d.ResetMinute ?? (object)DBNull.Value), ("$r", d.Rule), ("$u", d.UpdatedUtc));
        foreach (var s in sessions)
            Exec("INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc) VALUES ($a, $s, $e, $l)", ("$a", s.App), ("$s", s.Start.ToUnixTimeSeconds()),
                ("$e", s.End?.ToUnixTimeSeconds() ?? (object)DBNull.Value), ("$l", (s.End ?? s.Start).ToUnixTimeSeconds()));

        return path;
    }

    private sealed record Row(long App, string Name, bool Playing, long Played, long? Opened, string? Device, long Start, long Next, string Cells);

    private static Row Seen(Daily d) => new(d.AppId, d.Name, d.PlayingNow, d.PlayedSeconds, d.OpenedUtc, d.DeviceId, d.GameDayStartUtc, d.NextResetUtc,
        string.Join(' ', d.Cells.Select(c => char.ToLowerInvariant(c.ToString()[0]) + c.ToString()[1..])));

    private static Row Wanted(DailiesExpectedDaily d) => new(d.App, d.Name, d.Playing, d.PlayedSeconds, d.OpenedAt?.ToUnixTimeSeconds(), d.Device,
        d.GameDayStart.ToUnixTimeSeconds(), d.NextReset.ToUnixTimeSeconds(), string.Join(' ', d.Cells));
}

public sealed class DailiesDocument
{
    public required string TimeZoneId { get; set; }
    public required List<DailiesDevice> Devices { get; set; }
    public required List<DailiesCase> Cases { get; set; }
    public required List<DailiesReminderCase> ReminderCases { get; set; }
}

public sealed class DailiesReminderCase
{
    public required string Name { get; set; }
    public string? TimeZoneId { get; set; }
    public required List<DailiesApp> Apps { get; set; }
    public required List<DailiesRow> Dailies { get; set; }
    public required List<DailiesSession> Sessions { get; set; }
    public required DailiesReminderSettings Settings { get; set; }
    public required List<DailiesReminderCheck> Checks { get; set; }
}

public sealed class DailiesReminderSettings
{
    public required bool Enabled { get; set; }
    public required string Evening { get; set; }
    public required int LastCall { get; set; }
    public required bool RemindLater { get; set; }
}

public sealed class DailiesReminderCheck
{
    public required DateTimeOffset Now { get; set; }
    public required DailiesNotice? Notice { get; set; }
    public required string? Status { get; set; }
    public required DateTimeOffset? Next { get; set; }
}

public sealed class DailiesNotice
{
    public required string Title { get; set; }
    public required string Body { get; set; }
}

public sealed class DailiesDevice
{
    public required string Id { get; set; }
    public required string Name { get; set; }
    public required string Platform { get; set; }
    public required bool IsLocal { get; set; }
}

public sealed class DailiesCase
{
    public required string Name { get; set; }
    public string? TimeZoneId { get; set; }
    public required DateTimeOffset Now { get; set; }
    public required List<DailiesApp> Apps { get; set; }
    public required List<DailiesRow> Dailies { get; set; }
    public required List<DailiesSession> Sessions { get; set; }
    public required DailiesExpected Expected { get; set; }
}

public sealed class DailiesApp
{
    public required long Id { get; set; }
    public required string Name { get; set; }
    public string? Device { get; set; }
    public string Kind { get; set; } = "Gacha";
    public long? MainId { get; set; }
    public DateTimeOffset Added { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    public bool Retired { get; set; }
}

public sealed class DailiesRow
{
    public required long App { get; set; }
    public bool Enabled { get; set; } = true;
    public required int? ResetMinute { get; set; }
    public string Rule { get; set; } = "open";
    public long UpdatedUtc { get; set; } = 1;
}

public sealed class DailiesSession
{
    public required long App { get; set; }
    public required DateTimeOffset Start { get; set; }
    public required DateTimeOffset? End { get; set; }
}

public sealed class DailiesExpected
{
    public required DateTimeOffset? NextReset { get; set; }
    public required List<DailiesExpectedDaily> Left { get; set; }
    public required List<DailiesExpectedDaily> Done { get; set; }
}

public sealed class DailiesExpectedDaily
{
    public required long App { get; set; }
    public required string Name { get; set; }
    public required bool Playing { get; set; }
    public required long PlayedSeconds { get; set; }
    public required DateTimeOffset? OpenedAt { get; set; }
    public required string? Device { get; set; }
    public required DateTimeOffset GameDayStart { get; set; }
    public required DateTimeOffset NextReset { get; set; }
    public required List<string> Cells { get; set; }
}

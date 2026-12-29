using System.Globalization;
using TimeSink.Core.Data;
using TimeSink.Core.Settings;
using TimeSink.Core.Usage;

namespace TimeSink.Core.Dailies;

/// <summary>A dailies notification to show.</summary>
public sealed record DailyNotice(string Title, string Body);

/// <summary>What one reminder check found: the notification to show now, if any, and the line for the tray tooltip (null without Dailies, or when they are off).</summary>
public sealed record DailyCheck(DailyNotice? Notice, string? Status);

/// <summary>The reminder settings, read together. An evening of null is Off, and so is a last call of 0 hours.</summary>
public sealed record ReminderSettings(bool Enabled, TimeSpan? Evening, int LastCallHours, bool RemindLater)
{
    public static ReminderSettings From(AppSettings s) => new(
        s.Get(Setting.DailiesEnabled),
        TimeSpan.TryParseExact(s.Get(Setting.DailiesEvening), @"hh\:mm", CultureInfo.InvariantCulture, out var t) ? t : null,
        s.Get(Setting.DailiesLastCall),
        s.Get(Setting.DailiesRemindLater));

    /// <summary>Whether any reminder can come at all with these settings.</summary>
    public bool AnyOn => Enabled && (Evening is not null || LastCallHours > 0);
}

/// <summary>
/// Decides which dailies notification is due: the Evening reminder or the Last call. Pure logic over the database and a
/// supplied "now", like <c>AlertEngine</c>; the Agent only shows what <see cref="Check"/> returns. What was already shown is
/// remembered in <c>dailies.sent</c>, so a restart repeats nothing.
/// <list type="bullet">
/// <item><b>Evening:</b> the latest evening time at or before now, for the Dailies left that were already in their current Game
/// day at that time. A missed one therefore expires game by game as each resets. A game set up or changed after that time waits
/// for the next evening: the user was just looking at it.</item>
/// <item><b>Last call:</b> a Daily left within the chosen hours of its reset, once per game per Game day.</item>
/// <item><b>Never opened:</b> a game without a single Session on any device gets no reminder of either kind until it has been opened once.</item>
/// <item><b>Late:</b> more than <see cref="LateSeconds"/> past its time. With <c>dailies.remindLater</c> off it is marked sent and not shown.</item>
/// <item>One check shows one notification at most. When both are due the last call wins, unless the evening one lists other games too; then
/// one evening notification covers all of them. Both are marked sent.</item>
/// </list>
/// </summary>
/// <param name="clock">How a UTC instant is written as a clock time, in the user's format.</param>
public sealed class DailyReminders(Db db, TimeZoneInfo zone, Func<long, string> clock)
{
    public const long LateSeconds = 300;

    /// <summary>What a Windows balloon holds. Used on both platforms, so they show the same text.</summary>
    public const int MaxTitle = 63, MaxBody = 255;

    private readonly AppSettings _settings = AppSettings.ForDb(db);

    public DailyCheck Check(DateTimeOffset now)
    {
        var settings = ReminderSettings.From(_settings);
        if (!settings.Enabled) return new DailyCheck(null, null);
        var dailies = DailiesQuery.Run(db.Connection, now, zone, days: 1);
        return dailies.Count == 0 ? new DailyCheck(null, null) : new DailyCheck(Due(dailies, settings, now.ToUnixTimeSeconds()), Status(dailies));
    }

    private DailyNotice? Due(DailiesResult dailies, ReminderSettings settings, long now)
    {
        var stored = _settings.Get(Setting.DailiesSent) ?? "";
        var sent = stored.Split('|', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var keep = new HashSet<string>();

        var left = dailies.Left.Where(d => d.EverOpened).ToList();
        List<Daily> evening = [];
        if (settings.Evening is { } time)
        {
            var at = LatestEvening(time, now, zone);
            var token = string.Create(CultureInfo.InvariantCulture, $"E:{at}");
            if (!sent.Contains(token))
            {
                evening = left.Where(d => d.GameDayStartUtc <= at && d.ChangedUtc <= at).ToList();
                if (evening.Count > 0) keep.Add(token);
                if (now - at > LateSeconds && !settings.RemindLater) evening = [];
            }
        }

        // What was sent stays remembered while it could still be asked about, also when its setting is changed and changed back:
        // a last call until that Game day ends, an evening for two days.
        foreach (var token in sent)
            if (long.TryParse(token.AsSpan(token.LastIndexOf(':') + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var at)
                && at > (token.StartsWith("L:", StringComparison.Ordinal) ? now : now - 2 * 86400))
                keep.Add(token);
        List<Daily> last = [];
        if (settings.LastCallHours > 0)
            foreach (var d in left)
            {
                var at = d.NextResetUtc - settings.LastCallHours * 3600L;
                if (now < at || !keep.Add(string.Create(CultureInfo.InvariantCulture, $"L:{d.AppId}:{d.NextResetUtc}"))) continue;
                if (now - at <= LateSeconds || settings.RemindLater) last.Add(d);
            }

        var text = string.Join('|', keep.Order(StringComparer.Ordinal));
        if (text != stored) _settings.Set(Setting.DailiesSent, text);

        if (evening.Any(e => !last.Contains(e))) return Evening(Sorted(evening.Union(last)));
        return last.Count > 0 ? LastCall(Sorted(last), now) : null;
    }

    private static List<Daily> Sorted(IEnumerable<Daily> dailies) => dailies.OrderBy(d => d.NextResetUtc).ThenBy(d => d.Name, UsageRank.ByName).ToList();

    /// <summary>The latest instant at or before now at which the wall clock showed <paramref name="time"/>.</summary>
    private static long LatestEvening(TimeSpan time, long now, TimeZoneInfo zone)
    {
        var today = LocalDays.DateOf(now, zone);
        var at = LocalDays.AtTime(today, time, zone);
        return at <= now ? at : LocalDays.AtTime(today.AddDays(-1), time, zone);
    }

    // ---- text ---------------------------------------------------------------------------------------------

    private DailyNotice Evening(List<Daily> games) => games.Count == 1
        ? new DailyNotice("1 daily left", $"{games[0].Name} resets at {clock(games[0].NextResetUtc)}.")
        : new DailyNotice($"{games.Count} dailies left", List(games));

    private DailyNotice LastCall(List<Daily> games, long now)
    {
        if (games.Count > 1) return new DailyNotice($"{games.Count} dailies reset soon", List(games));
        var g = games[0];
        var rest = $" resets in {ResetTime.Countdown(g.NextResetUtc - now)}";
        var name = g.Name.Length + rest.Length <= MaxTitle ? g.Name : g.Name[..(MaxTitle - rest.Length - 1)].TrimEnd() + "\u2026";
        return new DailyNotice(name + rest, g.Rule == DoneRule.Play10 ? "You haven't played 10 minutes since the last reset." : "You haven't opened it since the last reset.");
    }

    /// <summary>"Resets: Blue Archive 02:00, Honkai: Star Rail 03:00." Games that do not fit are counted instead ("and 3 more"); a name is never cut.</summary>
    private string List(List<Daily> games)
    {
        var parts = games.Select(g => $"{g.Name} {clock(g.NextResetUtc)}").ToList();
        for (var shown = parts.Count; shown > 0; shown--)
        {
            var text = "Resets: " + string.Join(", ", parts.Take(shown)) + (shown < parts.Count ? $" and {parts.Count - shown} more." : ".");
            if (text.Length <= MaxBody) return text;
        }
        return $"The first resets at {clock(games[0].NextResetUtc)}.";
    }

    /// <summary>The tooltip's second line: "2 dailies left, next reset 02:00".</summary>
    private string Status(DailiesResult dailies) =>
        (dailies.Left.Count, dailies.Count) switch
        {
            (1, _) => "1 daily left",
            ( > 1, _) => $"{dailies.Left.Count} dailies left",
            (_, 1) => "1 daily done",
            _ => $"All {dailies.Count} dailies done",
        } + $", next reset {clock(dailies.NextResetUtc!.Value)}";

    // ---- the next one, for the Dailies screen ----------------------------------------------------------------

    /// <summary>
    /// When the next reminder would come if nothing more were played: a game done now is left again after its reset. Null when
    /// reminders or dailies are off, without Dailies, and when no game has been opened yet.
    /// </summary>
    public static long? Next(DailiesResult dailies, ReminderSettings settings, DateTimeOffset now, TimeZoneInfo zone)
    {
        if (!settings.Enabled) return null;
        var nowUtc = now.ToUnixTimeSeconds();
        var left = dailies.Left.Where(d => d.EverOpened).ToList();
        var all = left.Concat(dailies.Done).ToList();
        long? next = null;
        void Offer(long at) { if (at > nowUtc && (next is null || at < next)) next = at; }

        if (settings.Evening is { } time)
        {
            var today = LocalDays.DateOf(nowUtc, zone);
            // The first evening with a Daily left: one left now until its reset, or any that has reset by then.
            for (var i = 0; i <= 2; i++)
            {
                var at = LocalDays.AtTime(today.AddDays(i), time, zone);
                if (at > nowUtc && (left.Any(d => at < d.NextResetUtc) || all.Any(d => at >= d.NextResetUtc))) { Offer(at); break; }
            }
        }
        if (settings.LastCallHours > 0)
            foreach (var d in all)
            {
                var call = d.NextResetUtc - settings.LastCallHours * 3600L;
                Offer(!d.Done && call > nowUtc ? call : ResetTime.Next(d.ResetMinute, d.NextResetUtc, zone) - settings.LastCallHours * 3600L);
            }
        return next;
    }

    /// <summary><see cref="Next"/> with the settings stored in <paramref name="dbPath"/>.</summary>
    public static long? Next(string dbPath, DailiesResult dailies, DateTimeOffset now, TimeZoneInfo zone) =>
        Next(dailies, ReminderSettings.From(AppSettings.ForFile(dbPath)), now, zone);
}

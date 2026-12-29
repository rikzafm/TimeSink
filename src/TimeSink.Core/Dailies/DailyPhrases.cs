using TimeSink.Core.Theming;
using TimeSink.Core.Usage;

namespace TimeSink.Core.Dailies;

/// <summary>The lines the Dailies card and the Dailies screen say, chosen here so both platforms' views and both places agree.</summary>
public static class DailyPhrases
{
    /// <summary>A Daily left is urgent for the last hour before its reset: the card turns to the warning colour.</summary>
    public const long UrgentSeconds = 3600;

    public static bool IsUrgent(Daily daily, long nowUtc) => !daily.Done && daily.NextResetUtc - nowUtc < UrgentSeconds;

    /// <summary>"1 daily left", "3 dailies left", or with none left "All 4 dailies done".</summary>
    public static Phrase Headline(DailiesResult dailies) => (dailies.Left.Count, dailies.Done.Count) switch
    {
        (0, 1) => new Phrase(DailiesStringKeys.OneDone),
        (0, var done) => new Phrase(DailiesStringKeys.AllDone, done),
        (1, _) => new Phrase(DailiesStringKeys.OneLeft),
        var (left, _) => new Phrase(DailiesStringKeys.Left, left),
    };

    /// <summary>The right-hand end of the card's header. In the last hour it says so whether the card is folded or not.</summary>
    public static Phrase Note(DailiesResult dailies, bool folded, long nowUtc, Func<long, string> clock)
    {
        var next = dailies.NextResetUtc ?? nowUtc;
        if (dailies.Left.Count == 0) return new Phrase(DailiesStringKeys.NextResetAt, clock(next));
        if (IsUrgent(dailies.Left[0], nowUtc)) return new Phrase(DailiesStringKeys.ResetsIn, ResetTime.Countdown(next - nowUtc));
        return folded
            ? new Phrase(DailiesStringKeys.NextResetIn, ResetTime.Countdown(next - nowUtc))
            : new Phrase(DailiesStringKeys.DoneOf, dailies.Done.Count, dailies.Count);
    }

    /// <summary>The line under a game's name.</summary>
    /// <param name="otherDevice">The short name of the device it was opened on, when that was not this one.</param>
    public static Phrase Status(Daily daily, long nowUtc, TimeZoneInfo zone, Func<long, string> clock, string? otherDevice = null)
    {
        var resets = clock(daily.NextResetUtc);
        if (daily.Done)
            return otherDevice is null
                ? new Phrase(DailiesStringKeys.Opened, clock(daily.OpenedUtc!.Value), resets)
                : new Phrase(DailiesStringKeys.OpenedOn, clock(daily.OpenedUtc!.Value), otherDevice);
        if (daily.OpenedUtc is not null) // only Play 10 minutes can be opened and still left
        {
            var minutes = daily.PlayedSeconds / 60;
            return daily.PlayingNow
                ? new Phrase(DailiesStringKeys.Playing, minutes, DoneRules.PlaySeconds / 60)
                : new Phrase(DailiesStringKeys.Played, minutes, DoneRules.PlaySeconds / 60, resets);
        }
        if (!IsUrgent(daily, nowUtc)) return new Phrase(DailiesStringKeys.NotOpened, resets);
        var since = clock(daily.GameDayStartUtc);
        return UsageText.DayOf(daily.GameDayStartUtc, nowUtc, zone).Kind == DayKind.Today
            ? new Phrase(DailiesStringKeys.NotOpenedSince, since)
            : new Phrase(DailiesStringKeys.NotOpenedSinceYesterday, since);
    }
}

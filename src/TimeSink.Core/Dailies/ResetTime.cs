using System.Globalization;
using TimeSink.Core.Usage;

namespace TimeSink.Core.Dailies;

/// <summary>A Daily reset as the user types and reads it, and how long until it comes round. The value is local minutes after midnight (0 to 1439).</summary>
public static class ResetTime
{
    /// <summary>Accepts <c>3:00</c>, <c>03:00</c>, <c>15:30</c> and <c>3:00 am</c>, whatever clock the user has set, and also the user's own short time format, so a time that <see cref="Format"/> wrote always reads back.</summary>
    public static bool TryParse(string? text, CultureInfo culture, out int minute)
    {
        minute = 0;
        var t = (text ?? "").Trim();
        if (TryPlain(t, out minute)) return true;
        if (!DateTime.TryParseExact(t, culture.DateTimeFormat.ShortTimePattern, culture, DateTimeStyles.AllowWhiteSpaces, out var time)) return false;
        minute = time.Hour * 60 + time.Minute;
        return true;
    }

    private static bool TryPlain(string t, out int minute)
    {
        minute = 0;
        var half = t.EndsWith("am", StringComparison.OrdinalIgnoreCase) ? 0 : t.EndsWith("pm", StringComparison.OrdinalIgnoreCase) ? 12 : -1;
        if (half >= 0) t = t[..^2].TrimEnd();
        var colon = t.IndexOf(':');
        if (colon is < 1 or > 2 || t.Length != colon + 3) return false;
        if (!int.TryParse(t.AsSpan(0, colon), NumberStyles.None, CultureInfo.InvariantCulture, out var h) ||
            !int.TryParse(t.AsSpan(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var m) || m > 59) return false;
        if (half >= 0)
        {
            if (h is < 1 or > 12) return false;
            h = h % 12 + half;
        }
        if (h > 23) return false;
        minute = h * 60 + m;
        return true;
    }

    /// <summary>The time in the user's clock format: "03:00" or "3:00 am".</summary>
    public static string Format(int minute, CultureInfo culture) => ClockFormat.Clock(new DateTime(2000, 1, 1).AddMinutes(minute), culture);

    /// <summary>The time <paramref name="hours"/> later (or earlier), round the clock: one hour before 00:30 is 23:30.</summary>
    public static int Shift(int minute, int hours) => ((minute + hours * 60) % 1440 + 1440) % 1440;

    /// <summary>UTC seconds of the first reset after <paramref name="nowUtc"/>.</summary>
    public static long Next(int minute, long nowUtc, TimeZoneInfo zone) => GameDays.Last(1, nowUtc, minute, zone)[0].End;

    /// <summary>Time left as "6h 18m", rounded up to whole minutes, so it agrees with the clock on the wall: at 19:42:14 a reset at 02:00 is 6h 18m away.</summary>
    public static string Countdown(long seconds) => UsageText.HoursMinutes((Math.Max(0, seconds) + 59) / 60 * 60);

    /// <summary>Time left to the second, "06:18:05": what the Dailies card counts down.</summary>
    public static string Timer(long seconds)
    {
        var s = Math.Max(0, seconds);
        return string.Create(CultureInfo.InvariantCulture, $"{s / 3600:00}:{s / 60 % 60:00}:{s % 60:00}");
    }
}

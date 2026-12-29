using System.Globalization;
using TimeSink.Agent.Native;
using TimeSink.Core.Usage;

namespace TimeSink.Agent;

/// <summary>
/// Clock times in the user's Windows short time format, for notifications. The Agent runs with invariant globalization, so its
/// own culture always says 24 hours; the pattern is asked from Windows each time, which follows a change in Region settings.
/// </summary>
internal static class UserClock
{
    public static string Format(long utcSeconds) =>
        ClockFormat.Clock(TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(utcSeconds), TimeZoneInfo.Local).DateTime, Culture());

    private static unsafe CultureInfo Culture()
    {
        const int max = 80; // the most LOCALE_SSHORTTIME may return, with its terminator
        var text = stackalloc char[max];
        var length = NativeMethods.GetLocaleInfoEx(null, NativeMethods.LOCALE_SSHORTTIME, text, max);
        if (length <= 1) return CultureInfo.InvariantCulture;
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortTimePattern = new string(text, 0, length - 1);
        return culture;
    }
}

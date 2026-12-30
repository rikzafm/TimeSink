using System.Globalization;
using TimeSink.Core.Dailies;

namespace TimeSink.Tests.Dailies;

public sealed class ResetTimeTests
{
    private static CultureInfo Culture(string name, string? pattern = null)
    {
        var c = new CultureInfo(name, useUserOverride: false);
        if (pattern is not null) c.DateTimeFormat.ShortTimePattern = pattern;
        return c;
    }

    [Theory]
    [InlineData("3:00", 180)]
    [InlineData("03:00", 180)]
    [InlineData(" 3:00 am ", 180)]
    [InlineData("3:00AM", 180)]
    [InlineData("3:00 pm", 900)]
    [InlineData("12:00 am", 0)]
    [InlineData("12:30 pm", 750)]
    [InlineData("15:30", 930)]
    [InlineData("0:00", 0)]
    [InlineData("23:59", 1439)]
    public void Both_clocks_are_read_whatever_the_user_has_set(string text, int minute)
    {
        foreach (var culture in new[] { Culture("en-US"), Culture("en-GB"), Culture("id-ID") })
        {
            ResetTime.TryParse(text, culture, out var read).Should().BeTrue(culture.Name);
            read.Should().Be(minute, culture.Name);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("3")]
    [InlineData("abc")]
    [InlineData("25:00")]
    [InlineData("24:00")]
    [InlineData("3:60")]
    [InlineData("3:0")]
    [InlineData("003:00")]
    [InlineData("13:00 pm")]
    [InlineData("-3:00")]
    [InlineData("3:00 xm")]
    [InlineData("03:00:00")]
    public void Anything_else_is_refused(string? text)
    {
        foreach (var culture in new[] { Culture("en-US"), Culture("en-GB") })
            ResetTime.TryParse(text, culture, out _).Should().BeFalse(culture.Name);
    }

    [Theory]
    [InlineData("en-US", "h:mm tt", 180, "3:00 am")]
    [InlineData("en-GB", "HH:mm", 180, "03:00")]
    [InlineData("id-ID", "HH.mm", 1410, "23.30")]
    [InlineData("en-US", "h:mm tt", 0, "12:00 am")]
    public void A_time_is_written_in_the_users_format_and_reads_back(string culture, string pattern, int minute, string expected)
    {
        var c = Culture(culture, pattern);
        ResetTime.Format(minute, c).Should().Be(expected);
        ResetTime.TryParse(expected, c, out var read).Should().BeTrue();
        read.Should().Be(minute);
    }

    [Theory]
    [InlineData(30, -1, 1410)]
    [InlineData(1410, 1, 30)]
    [InlineData(185, 1, 245)]
    [InlineData(0, -1, 1380)]
    public void An_hour_up_or_down_goes_round_the_clock_and_keeps_the_minutes(int minute, int hours, int expected) =>
        ResetTime.Shift(minute, hours).Should().Be(expected);

    [Theory]
    [InlineData(0, "0m")]
    [InlineData(1, "1m")]
    [InlineData(60, "1m")]
    [InlineData(3599, "1h 00m")]
    [InlineData(22680, "6h 18m")]
    [InlineData(22666, "6h 18m")]
    public void The_time_left_is_rounded_up_to_whole_minutes(long seconds, string expected) =>
        ResetTime.Countdown(seconds).Should().Be(expected);

    [Fact]
    public void The_next_reset_is_later_today_or_tomorrow_and_never_now()
    {
        var noon = new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
        ResetTime.Next(13 * 60, noon, TimeZoneInfo.Utc).Should().Be(noon + 3600);
        ResetTime.Next(12 * 60, noon, TimeZoneInfo.Utc).Should().Be(noon + 86400);
        ResetTime.Next(11 * 60, noon, TimeZoneInfo.Utc).Should().Be(noon + 23 * 3600);
    }

    [Theory]
    [InlineData(6 * 3600 + 18 * 60 + 5, "06:18:05")]
    [InlineData(59, "00:00:59")]
    [InlineData(24 * 3600, "24:00:00")]
    [InlineData(0, "00:00:00")]
    [InlineData(-5, "00:00:00")]
    public void Timer_counts_to_the_second(long seconds, string expected) => ResetTime.Timer(seconds).Should().Be(expected);
}

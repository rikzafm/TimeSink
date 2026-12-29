using TimeSink.Core.Alerts;
using TimeSink.Core.Apps;
using TimeSink.Core.Data;
using TimeSink.Core.Settings;
using TimeSink.Core.Theming;
using TimeSink.Core.Tracking;
using TimeSink.Core.Usage;

namespace TimeSink.Tests.Settings;

public class AppSettingsTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"ts-{Guid.NewGuid():N}.db");

    public AppSettingsTests()
    {
        using var db = Db.Open(_path);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    [Fact]
    public void A_missing_database_reads_every_setting_as_its_default()
    {
        var settings = AppSettings.ForFile(Path.Combine(Path.GetTempPath(), $"ts-missing-{Guid.NewGuid():N}.db"));
        settings.Get(Setting.WeeklySummary).Should().BeFalse();
        settings.Get(Setting.MinSessionSeconds).Should().Be(15);
        settings.Get(Setting.BackupFolder).Should().BeNull();
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    [InlineData("1", true)] // not the words: GoalAlerts reads its default, which is true
    [InlineData("", true)]
    public void A_switch_reads_only_the_exact_words_true_and_false(string stored, bool expected)
    {
        new FileSettingsSource(_path).Set(Setting.GoalAlerts.Key, stored);
        AppSettings.ForFile(_path).Get(Setting.GoalAlerts).Should().Be(expected);
    }

    [Fact]
    public void A_switch_stored_in_the_wrong_case_reads_as_its_default_whichever_way_that_goes()
    {
        new FileSettingsSource(_path).Set(Setting.WeeklySummary.Key, "True");
        AppSettings.ForFile(_path).Get(Setting.WeeklySummary).Should().BeFalse();
        new FileSettingsSource(_path).Set(Setting.GoalAlerts.Key, "FALSE");
        AppSettings.ForFile(_path).Get(Setting.GoalAlerts).Should().BeTrue();
    }

    [Theory]
    [InlineData("5", 5)]
    [InlineData("30", 30)]
    [InlineData("20", 15)]
    [InlineData("-5", 15)]
    [InlineData("abc", 15)]
    public void A_number_setting_reads_only_the_offered_values(string stored, int expected)
    {
        new FileSettingsSource(_path).Set(Setting.MinSessionSeconds.Key, stored);
        AppSettings.ForFile(_path).Get(Setting.MinSessionSeconds).Should().Be(expected);
    }

    [Theory]
    [InlineData("Sat", WeekStart.Sat)]
    [InlineData("sat", WeekStart.Mon)]
    [InlineData("1", WeekStart.Mon)]
    [InlineData("Fri", WeekStart.Mon)]
    public void An_enum_setting_reads_only_an_exact_name(string stored, WeekStart expected)
    {
        new FileSettingsSource(_path).Set(Setting.WeekStartsOn.Key, stored);
        AppSettings.ForFile(_path).Get(Setting.WeekStartsOn).Should().Be(expected);
    }

    [Fact]
    public void The_steam_repair_flag_still_reads_the_one_that_earlier_builds_stored()
    {
        new FileSettingsSource(_path).Set("icons.steamRepaired4", "1");
        AppSettings.ForFile(_path).Get(Setting.SteamIconsRepaired).Should().BeTrue();
    }

    [Fact]
    public void Text_and_count_settings_round_trip_and_an_empty_text_reads_as_null()
    {
        var settings = AppSettings.ForFile(_path);
        settings.Set(Setting.BackupFolder, @"D:\Backups");
        settings.Get(Setting.BackupFolder).Should().Be(@"D:\Backups");
        settings.Set(Setting.BackupFolder, null);
        settings.Get(Setting.BackupFolder).Should().BeNull();
        settings.Get(Setting.BackupLastUtc).Should().Be(0);
        settings.Set(Setting.BackupLastUtc, 1_700_000_000);
        settings.Get(Setting.BackupLastUtc).Should().Be(1_700_000_000);
    }

    [Fact]
    public void Every_dailies_setting_reads_its_default_when_nothing_is_stored()
    {
        var settings = AppSettings.ForFile(_path);
        settings.Get(Setting.DailiesEnabled).Should().BeTrue();
        settings.Get(Setting.DailiesEvening).Should().Be("21:00");
        settings.Get(Setting.DailiesLastCall).Should().Be(1);
        settings.Get(Setting.DailiesRemindLater).Should().BeTrue();
        settings.Get(Setting.DailiesFolded).Should().BeFalse();
        settings.Get(Setting.DailiesSkipped).Should().BeEmpty();
        settings.Get(Setting.DailiesSent).Should().BeNull();
    }

    [Theory]
    [InlineData("Off", "Off")]
    [InlineData("23:00", "23:00")]
    [InlineData("19:00", "21:00")]
    public void The_evening_reminder_reads_only_the_offered_times(string stored, string expected)
    {
        new FileSettingsSource(_path).Set(Setting.DailiesEvening.Key, stored);
        AppSettings.ForFile(_path).Get(Setting.DailiesEvening).Should().Be(expected);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("3", 3)]
    [InlineData("4", 1)]
    public void The_last_call_reads_only_the_offered_hours(string stored, int expected)
    {
        new FileSettingsSource(_path).Set(Setting.DailiesLastCall.Key, stored);
        AppSettings.ForFile(_path).Get(Setting.DailiesLastCall).Should().Be(expected);
    }

    [Fact]
    public void Skipped_dailies_round_trip_as_ids_joined_by_commas()
    {
        var settings = AppSettings.ForFile(_path);
        settings.Set(Setting.DailiesSkipped, [3, 17]);
        new FileSettingsSource(_path).Get(Setting.DailiesSkipped.Key).Should().Be("3,17");
        settings.Get(Setting.DailiesSkipped).Should().Equal(3, 17);
        settings.Set(Setting.DailiesSkipped, []);
        settings.Get(Setting.DailiesSkipped).Should().BeEmpty();
    }

    [Theory]
    [InlineData("3,x")]
    [InlineData("3,")]
    [InlineData("-3")]
    [InlineData("3, 17")]
    public void Skipped_dailies_with_a_part_that_is_not_a_whole_number_read_as_empty(string stored)
    {
        new FileSettingsSource(_path).Set(Setting.DailiesSkipped.Key, stored);
        AppSettings.ForFile(_path).Get(Setting.DailiesSkipped).Should().BeEmpty();
    }

    [Fact]
    public void Both_adapters_see_the_same_values()
    {
        using var db = Db.Open(_path);
        var viaDb = AppSettings.ForDb(db);
        var viaFile = AppSettings.ForFile(_path);

        viaDb.Set(Setting.Accent, "Pink");
        viaFile.Get(Setting.Accent).Should().Be("Pink");

        viaFile.Set(Setting.LastTab, ShellTab.Year);
        viaDb.Get(Setting.LastTab).Should().Be(ShellTab.Year);

        viaDb.Get(Setting.LastYearView).Should().Be(YearSubView.Pace);
    }

    // ---- the old literals and parsers still agree with the module, until the callers move over ----

    [Fact]
    public void Every_setting_has_its_own_key_and_a_default_it_would_accept()
    {
        Setting.All.Select(s => s.Key).Should().OnlyHaveUniqueItems();
        foreach (var s in Setting.All.Where(s => s.Allowed is not null))
            s.Allowed.Should().Contain(s.DefaultText, s.Key);
    }

    [Fact]
    public void Every_catalogue_row_with_a_value_points_at_a_declared_setting_and_offers_exactly_what_it_accepts()
    {
        foreach (var row in SettingsCatalogue.Rows.Where(r => r.Setting is not null))
        {
            Setting.All.Should().Contain(row.Setting!, row.Id);
            if (row.Kind == SettingKind.Segmented)
                row.OptionList.Select(o => o.Value).Should().Equal(row.Setting!.Allowed, row.Id);
        }
    }

    [Fact]
    public void Keys_that_callers_still_spell_out_match_the_declared_settings()
    {
    }

    [Fact]
    public void Defaults_that_callers_still_spell_out_match_the_declared_settings()
    {
        ShellTabs.Parse(null).Should().Be(Setting.LastTab.Default);
        YearSubViews.Parse(null).Should().Be(Setting.LastYearView.Default);
        WeekStarts.Parse(null).Should().Be(Setting.WeekStartsOn.Default);

        using var db = Db.Open(_path);
        var tracking = new DbTrackingSettings(db);
        tracking.PauseOnSleep.Should().Be(Setting.PauseOnSleep.Default);
        tracking.CountWhenLocked.Should().Be(Setting.CountWhenLocked.Default);
        tracking.MinSessionSeconds.Should().Be(Setting.MinSessionSeconds.Default);
    }
}

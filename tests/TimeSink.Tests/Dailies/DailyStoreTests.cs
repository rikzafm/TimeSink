using TimeSink.Core.Apps;
using TimeSink.Core.Backup;
using TimeSink.Core.Dailies;
using TimeSink.Core.Data;
using TimeSink.Core.Devices;
using TimeSink.Core.Usage;
using TimeSink.Tests.Backup;

namespace TimeSink.Tests.Dailies;

public sealed class DailyStoreTests : IDisposable
{
    private const long Now = 1_800_000_000;
    private static readonly DailySetup AtThree = new(true, 180, DoneRule.Play10);
    private static readonly DailySetup AtFive = new(true, 300);

    private readonly BackupTestRig _rig = new();

    public void Dispose() => _rig.Dispose();

    /// <summary>A database with the tracked Gacha apps a, b, c (ids 1, 2, 3).</summary>
    private string Games(string name = "live.db")
    {
        var path = _rig.NewDb(name);
        using var db = Db.Open(path);
        foreach (var app in new[] { "a", "b", "c" }) db.InsertApp($@"c:\{app}.exe", app, 1_700_000_000);
        _rig.Exec(path, "UPDATE apps SET kind = 2");
        return path;
    }

    private static void With(string db, Action<AppLibrary> change)
    {
        using var library = AppLibrary.Open(db);
        change(library);
    }

    [Fact]
    public void A_game_never_set_up_has_nothing_stored_and_a_saved_setup_reads_back()
    {
        var db = Games();
        DailyStore.Get(db, 1).Should().BeNull();
        DailyStore.Save(db, 1, AtThree, Now);
        DailyStore.Get(db, 1).Should().Be(AtThree);
        DailyStore.Save(db, 1, new DailySetup(false, null), Now + 1);
        DailyStore.Get(db, 1).Should().Be(new DailySetup(false, null));
        DailyStore.Get(db, 2).Should().BeNull();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1440)]
    public void A_reset_outside_the_day_is_refused(int minute)
    {
        var db = Games();
        var act = () => DailyStore.Save(db, 1, new DailySetup(true, minute), Now);
        act.Should().Throw<ArgumentOutOfRangeException>();
        DailyStore.Get(db, 1).Should().BeNull();
    }

    [Fact]
    public void Changing_the_type_away_from_Gacha_and_back_keeps_the_stored_setup()
    {
        var db = Games();
        DailyStore.Save(db, 1, AtThree, Now);
        With(db, l => l.SetKind(1, AppKind.Game));
        Left(db).Should().BeEmpty();
        With(db, l => l.SetKind(1, AppKind.Gacha));
        Left(db).Should().Equal((1L, 180));
        DailyStore.Get(db, 1).Should().Be(AtThree);
    }

    // ---- merging, unmerging, make main ----

    [Fact]
    public void Merging_keeps_the_reset_time_whichever_of_the_two_apps_had_it()
    {
        var db = Games();
        DailyStore.Save(db, 1, AtThree, Now);
        With(db, l => l.Merge(2, 1).Should().BeTrue()); // the Main app has it
        DailyStore.Get(db, 1).Should().Be(AtThree);
        DailyStore.Get(db, 2).Should().Be(AtThree);

        With(db, l => l.Merge(1, 3).Should().BeTrue()); // now a Merged app has it
        foreach (var id in new long[] { 1, 2, 3 }) DailyStore.Get(db, id).Should().Be(AtThree);
        Left(db).Should().Equal((3L, 180));
    }

    [Fact]
    public void Two_games_with_a_reset_time_merge_to_the_one_changed_last()
    {
        var db = Games();
        DailyStore.Save(db, 1, AtFive, Now);
        DailyStore.Save(db, 2, AtThree, Now + 1);
        With(db, l => l.Merge(2, 1));
        DailyStore.Get(db, 1).Should().Be(AtThree);
    }

    [Fact]
    public void A_change_made_on_a_merged_app_goes_to_the_main_app_and_stays_with_it_after_unmerging()
    {
        var db = Games();
        With(db, l => l.Merge(2, 1));
        DailyStore.Save(db, 2, AtThree, Now);
        _rig.Rows(db, "SELECT app_id, updated_utc FROM app_dailies").Should().Equal($"1|{Now}");

        With(db, l => l.Unmerge(2));
        DailyStore.Get(db, 1).Should().Be(AtThree);
        DailyStore.Get(db, 2).Should().BeNull();
    }

    [Fact]
    public void Unmerging_gives_each_app_back_the_reset_time_set_on_it()
    {
        var db = Games();
        DailyStore.Save(db, 1, AtFive, Now);
        DailyStore.Save(db, 2, AtThree, Now + 1);
        With(db, l => l.Merge(2, 1));
        With(db, l => l.Unmerge(2));
        DailyStore.Get(db, 1).Should().Be(AtFive);
        DailyStore.Get(db, 2).Should().Be(AtThree);
    }

    [Fact]
    public void Make_main_keeps_the_reset_time_and_a_later_change_wins_over_it()
    {
        var db = Games();
        With(db, l => l.Merge(2, 1));
        DailyStore.Save(db, 1, AtThree, Now);
        With(db, l => l.MakeMain(2).Should().BeTrue());
        DailyStore.Get(db, 1).Should().Be(AtThree);
        DailyStore.Get(db, 2).Should().Be(AtThree);
        Left(db).Should().Equal((2L, 180));

        DailyStore.Save(db, 1, AtFive, Now + 1);
        Left(db).Should().Equal((2L, 300));
    }

    [Fact]
    public void Stopping_a_game_hides_its_Daily_and_restoring_it_brings_the_setup_back()
    {
        var db = Games();
        DailyStore.Save(db, 1, AtThree, Now);
        With(db, l => l.Retire(1, Now));
        Left(db).Should().BeEmpty();
        DailyStore.Get(db, 1).Should().Be(AtThree);
        With(db, l => l.Restore(1, Now));
        Left(db).Should().Equal((1L, 180));
    }

    // ---- two changes at once ----

    [Fact]
    public void Two_changes_in_the_same_second_are_stored_with_different_times()
    {
        var db = Games();
        DailyStore.Save(db, 1, AtThree, Now);
        DailyStore.Save(db, 1, AtFive, Now);
        DailyStore.Get(db, 1).Should().Be(AtFive);
        _rig.Rows(db, "SELECT updated_utc FROM app_dailies").Should().Equal($"{Now + 1}");
        DailyStore.Save(db, 1, AtThree, Now + 60);
        _rig.Rows(db, "SELECT updated_utc FROM app_dailies").Should().Equal($"{Now + 60}");
    }

    [Fact]
    public void A_change_wins_over_a_member_whose_row_has_a_later_time()
    {
        var db = Games();
        DailyStore.Save(db, 2, AtThree, Now + 500); // as from a device whose clock runs ahead
        With(db, l => l.Merge(2, 1));
        DailyStore.Save(db, 1, AtFive, Now);
        DailyStore.Get(db, 1).Should().Be(AtFive);
        Left(db).Should().Equal((1L, 300));
    }

    // ---- the query ignores what the view is showing ----

    [Theory]
    [InlineData(DeviceScope.This, false)]
    [InlineData(DeviceScope.This, true)]
    [InlineData(DeviceScope.All, false)]
    [InlineData(DeviceScope.All, true)]
    public void The_device_scope_and_the_games_filter_change_nothing(DeviceScope scope, bool gamesOnly)
    {
        var db = Games();
        _rig.Exec(db, "INSERT INTO devices (device_id, name, platform, is_local, first_seen_utc) VALUES ('mac', 'Mac', 'macos', 0, '');" +
                      "UPDATE apps SET device_id = 'mac', canonical_id = 1 WHERE id = 2;" +
                      $"INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc) VALUES (2, {Now - 300}, {Now - 100}, {Now - 100})");
        DailyStore.Save(db, 1, AtFive, Now);

        var result = DailiesQuery.Run(new UsageContext(DateTimeOffset.FromUnixTimeSeconds(Now), TimeZoneInfo.Utc, null, () => null, () => WeekStart.Mon, gamesOnly, db, scope));

        result.Left.Should().BeEmpty();
        result.Done.Should().ContainSingle().Which.DeviceId.Should().Be("mac");
    }

    [Fact]
    public void An_open_Session_the_Agent_says_is_not_running_counts_only_to_its_last_heartbeat()
    {
        var db = Games();
        DailyStore.Save(db, 1, AtFive, Now);
        var reset = DailiesQuery.Run(Ctx(db, Now, null)).Left.Single().GameDayStartUtc;
        _rig.Exec(db, $"INSERT INTO sessions (app_id, start_utc, last_seen_utc) VALUES (1, {reset - 600}, {reset - 60})");

        DailiesQuery.Run(Ctx(db, reset + 5, [1L])).Done.Should().ContainSingle().Which.PlayingNow.Should().BeTrue();
        DailiesQuery.Run(Ctx(db, reset + 5, [])).Left.Should().ContainSingle().Which.PlayingNow.Should().BeFalse();
    }

    // ---- restore and deletion ----

    [Fact]
    public void A_merge_restore_copies_rows_for_matched_and_added_apps_and_the_newer_one_wins()
    {
        var backup = Games("other.db");
        DailyStore.Save(backup, 1, AtThree, Now);     // newer than the live row
        DailyStore.Save(backup, 2, AtThree, Now);     // older than the live row
        DailyStore.Save(backup, 3, AtThree, Now);     // an app the live database does not have
        var file = _rig.P("other.timesink");
        BackupService.Create(backup, file, DateTimeOffset.FromUnixTimeSeconds(Now));

        var live = _rig.NewDb("live.db");
        using (var db = Db.Open(live))
        {
            db.InsertApp(@"c:\b.exe", "b", 1_700_000_000); // ids differ from the backup's
            db.InsertApp(@"c:\a.exe", "a", 1_700_000_000);
        }
        DailyStore.Save(live, 1, AtFive, Now + 10);
        DailyStore.Save(live, 2, AtFive, Now - 10);

        string[] expected = [$"a|180|play10|{Now}", $"b|300|open|{Now + 10}", $"c|180|play10|{Now}"];
        const string rows = "SELECT a.display_name, d.reset_minute, d.done_rule, d.updated_utc FROM app_dailies d JOIN apps a ON a.id = d.app_id ORDER BY 1";
        RestoreService.Merge(file, live, TimeZoneInfo.Utc);
        _rig.Rows(live, rows).Should().Equal(expected);
        RestoreService.Merge(file, live, TimeZoneInfo.Utc);
        _rig.Rows(live, rows).Should().Equal(expected);
    }

    [Fact]
    public void A_replace_restore_brings_the_dailies_back()
    {
        var db = Games();
        DailyStore.Save(db, 1, AtThree, Now);
        var file = _rig.P("snap.timesink");
        BackupService.Create(db, file, DateTimeOffset.FromUnixTimeSeconds(Now));
        DailyStore.Save(db, 1, AtFive, Now + 1);
        DailyStore.Save(db, 2, AtFive, Now + 1);

        RestoreService.Replace(file, db, _rig.P("backups"), DateTimeOffset.FromUnixTimeSeconds(Now + 2), TimeZoneInfo.Utc);

        DailyStore.Get(db, 1).Should().Be(AtThree);
        DailyStore.Get(db, 2).Should().BeNull();
    }

    [Fact]
    public void Deleting_a_devices_history_also_deletes_the_dailies_of_its_apps()
    {
        var path = Games();
        _rig.Exec(path, "INSERT INTO devices (device_id, name, platform, is_local, first_seen_utc) VALUES ('mac', 'Mac', 'macos', 0, ''); UPDATE apps SET device_id = 'mac' WHERE id = 2");
        DailyStore.Save(path, 1, AtThree, Now);
        DailyStore.Save(path, 2, AtThree, Now);
        using (var db = Db.Open(path)) DeviceIdentity.DeleteDeviceHistory(db, "mac");
        _rig.Rows(path, "SELECT app_id FROM app_dailies").Should().Equal("1");
    }

    /// <summary>Games a, b, c where b and c belong to a Mac, each with an icon, a goal and a Session.</summary>
    private string TwoDevices(string merges)
    {
        var path = Games();
        _rig.Exec(path, "INSERT INTO devices (device_id, name, platform, is_local, first_seen_utc) VALUES ('mac', 'Mac', 'macos', 0, '');" +
                        "UPDATE apps SET device_id = 'mac' WHERE id > 1;" +
                        "INSERT INTO icons SELECT id, x'01', 'h' FROM apps; INSERT INTO goals SELECT id, 'limit', 100 * id FROM apps;" +
                        "INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc) SELECT id, 1000 * id, 1000 * id + 50, 1000 * id + 50 FROM apps;" + merges);
        return path;
    }

    private void Delete(string path, string device)
    {
        using (var db = Db.Open(path)) DeviceIdentity.DeleteDeviceHistory(db, device);
        _rig.Rows(path, "PRAGMA foreign_key_check").Should().BeEmpty();
        _rig.Scalar<long>(path, $"SELECT COUNT(*) FROM apps WHERE device_id = '{device}'").Should().Be(0);
    }

    [Fact]
    public void Deleting_a_device_whose_app_is_the_Main_app_keeps_the_other_devices_game_with_its_reset_time()
    {
        var path = TwoDevices("UPDATE apps SET canonical_id = 2 WHERE id = 1; UPDATE apps SET kind = NULL WHERE id = 1; DELETE FROM goals WHERE app_id = 1;");
        DailyStore.Save(path, 1, AtThree, Now); // goes to the Mac's app, the Main app
        Delete(path, "mac");
        DailyStore.Get(path, 1).Should().Be(AtThree);
        Left(path).Should().Equal((1L, 180));
        _rig.Rows(path, "SELECT id, canonical_id, kind FROM apps").Should().Equal("1||2");
        _rig.Rows(path, "SELECT app_id, seconds_per_day FROM goals").Should().Equal("1|200");
        _rig.Rows(path, "SELECT app_id, start_utc FROM sessions").Should().Equal("1|1000");
        _rig.Rows(path, "SELECT app_id FROM icons").Should().Equal("1");
    }

    [Theory]
    [InlineData(10, 180)] // the deleted app's row is the newer one
    [InlineData(-10, 300)]
    public void Deleting_a_device_whose_app_is_merged_passes_on_its_reset_time_only_when_it_is_newer(int later, int expected)
    {
        var path = TwoDevices("");
        DailyStore.Save(path, 1, AtFive, Now);
        DailyStore.Save(path, 2, AtThree, Now + later);
        With(path, l => l.Merge(2, 1));
        Delete(path, "mac");
        DailyStore.Get(path, 1)!.ResetMinute.Should().Be(expected);
        _rig.Scalar<long>(path, "SELECT updated_utc FROM app_dailies").Should().Be(Math.Max(Now, Now + later));
    }

    [Fact]
    public void Apps_that_stay_keep_together_under_the_first_tracked_one()
    {
        var path = TwoDevices("UPDATE apps SET device_id = 'mac' WHERE id = 1; UPDATE apps SET device_id = (SELECT value FROM settings WHERE key = 'device.id'), canonical_id = 1 WHERE id > 1; UPDATE apps SET state = 'retired' WHERE id = 2;");
        Delete(path, "mac");
        _rig.Rows(path, "SELECT id, canonical_id FROM apps ORDER BY id").Should().Equal("2|3", "3|");
    }

    [Fact]
    public void A_merge_restore_keeps_a_type_set_by_hand_on_the_apps_it_adds_and_leaves_existing_ones_alone()
    {
        var backup = Games("other.db"); // names nothing could detect, marked Gacha by hand
        _rig.Exec(backup, "UPDATE apps SET is_background = 1, updated_utc = 77 WHERE id = 1");
        DailyStore.Save(backup, 1, AtThree, Now);
        var file = _rig.P("other.timesink");
        BackupService.Create(backup, file, DateTimeOffset.FromUnixTimeSeconds(Now));
        var live = _rig.NewDb("live.db");
        using (var db = Db.Open(live)) db.InsertApp(@"c:\b.exe", "b", 1_700_000_000);

        RestoreService.Merge(file, live, TimeZoneInfo.Utc);

        _rig.Rows(live, "SELECT display_name, kind, is_background, updated_utc FROM apps ORDER BY 1").Should().Equal("a|2|1|77", "b||0|0", "c|2|0|0");
        DailiesQuery.Run(Ctx(live, Now, null)).Left.Should().ContainSingle().Which.Name.Should().Be("a");
    }

    private static UsageContext Ctx(string db, long nowUtc, IReadOnlyCollection<long>? running) =>
        new(DateTimeOffset.FromUnixTimeSeconds(nowUtc), TimeZoneInfo.Utc, running, () => null, () => WeekStart.Mon, dbPath: db);

    /// <summary>The Dailies left: the Main app's id and the reset in minutes after midnight (UTC).</summary>
    private static IEnumerable<(long, int)> Left(string db) =>
        DailiesQuery.Run(Ctx(db, Now, null)).Left.Select(d => (d.AppId, (int)(d.NextResetUtc % 86400 / 60)));
}

using System.IO.Compression;
using Microsoft.Data.Sqlite;
using TimeSink.Core.Apps;
using TimeSink.Core.Dailies;
using TimeSink.Core.Data;
using TimeSink.Core.Sync;
using TimeSink.Tests.Backup;

namespace TimeSink.Tests.Sync;

/// <summary>Reset times travelling between a PC and a Mac: two databases that import each other's snapshot, with one game tracked on both.</summary>
public sealed class DailiesSyncTests : IDisposable
{
    private const long Now = 1_800_000_000;
    private static readonly DailySetup AtThree = new(true, 180, DoneRule.Play10);
    private static readonly DailySetup AtFive = new(false, 300);

    private readonly BackupTestRig _rig = new();
    private readonly string _pc, _mac;
    private int _round;

    public DailiesSyncTests()
    {
        _pc = Device("pc", "windows", @"c:\game.exe", "");
        _mac = Device("mac", "macos", "/Applications/Game.app", "com.game");
        Exchange(); // each knows the other's app, and the two are merged
    }

    public void Dispose() => _rig.Dispose();

    private string Device(string id, string platform, string exe, string bundle)
    {
        var path = _rig.NewDb(id + ".db");
        _rig.Exec(path, $"""
            PRAGMA foreign_keys = OFF;
            INSERT OR REPLACE INTO settings (key, value) VALUES ('device.id', '{id}'), ('device.name', '{id}'), ('dailies.evening', '22:00');
            UPDATE devices SET device_id = '{id}', name = '{id}', platform = '{platform}' WHERE is_local = 1;
            INSERT INTO apps (exe_path, bundle_id, display_name, added_utc, device_id, kind) VALUES ('{exe}', '{bundle}', 'Game', 1700000000, '{id}', 2);
            PRAGMA foreign_keys = ON;
            """);
        return path;
    }

    private string Export(string db) => SyncWriter.Write(db, _rig.P("sync"), DateTimeOffset.FromUnixTimeSeconds(Now + ++_round));

    private void Import(string file, string db)
    {
        SyncReader.Import(file, db, TimeZoneInfo.Utc).Status.Should().Be(SyncStatus.Success);
        using var open = Db.Open(db);
        TimeSink.Core.Devices.DeviceIdentity.MergeMatchingCrossDeviceApps(open);
    }

    /// <summary>One full sync: the PC's file to the Mac, then the Mac's to the PC.</summary>
    private void Exchange()
    {
        Import(Export(_pc), _mac);
        Import(Export(_mac), _pc);
    }

    private long Own(string db, string device) => _rig.Scalar<long>(db, $"SELECT id FROM apps WHERE device_id = '{device}'");

    private DailySetup? On(string db, string device) => DailyStore.Get(db, Own(db, device));

    /// <summary>The stored rows, independent of the ids each database gave its apps.</summary>
    private List<string> Rows(string db) => _rig.Rows(db, "SELECT a.device_id, d.enabled, d.reset_minute, d.done_rule, d.updated_utc FROM app_dailies d JOIN apps a ON a.id = d.app_id ORDER BY 1");

    [Fact]
    public void A_reset_time_set_on_one_device_appears_on_the_other()
    {
        DailyStore.Save(_pc, Own(_pc, "pc"), AtThree, Now);
        Exchange();
        On(_mac, "mac").Should().Be(AtThree);
        On(_mac, "pc").Should().Be(AtThree);
    }

    [Fact]
    public void A_newer_edit_on_the_other_device_wins_and_an_older_one_does_not()
    {
        DailyStore.Save(_pc, Own(_pc, "pc"), AtThree, Now);
        Exchange();
        DailyStore.Save(_mac, Own(_mac, "mac"), AtFive, Now + 10);
        Exchange();
        On(_pc, "pc").Should().Be(AtFive);
        On(_mac, "mac").Should().Be(AtFive);

        // An older change that had not seen the newer one loses.
        DailyStore.Save(_mac, Own(_mac, "mac"), AtThree, Now + 100);
        DailyStore.Save(_pc, Own(_pc, "pc"), AtFive, Now + 50);
        Exchange();
        On(_pc, "pc").Should().Be(AtThree);
        On(_mac, "mac").Should().Be(AtThree);
    }

    [Fact]
    public void The_second_of_two_changes_in_one_second_arrives_although_the_first_was_read_already()
    {
        DailyStore.Save(_pc, Own(_pc, "pc"), AtThree, Now);
        Import(Export(_pc), _mac);
        DailyStore.Save(_pc, Own(_pc, "pc"), AtFive, Now);
        Import(Export(_pc), _mac);
        On(_mac, "mac").Should().Be(AtFive);
    }

    [Fact]
    public void A_change_wins_over_the_one_already_read_even_when_this_clock_runs_behind()
    {
        DailyStore.Save(_mac, Own(_mac, "mac"), AtFive, Now + 10);
        Exchange();
        DailyStore.Save(_pc, Own(_pc, "pc"), AtThree, Now);
        Exchange();
        On(_mac, "mac").Should().Be(AtThree);
    }

    [Fact]
    public void Several_rounds_change_nothing_more_and_no_device_rewrites_the_time_of_a_change()
    {
        DailyStore.Save(_pc, Own(_pc, "pc"), AtThree, Now);
        DailyStore.Save(_mac, Own(_mac, "mac"), AtFive, Now + 10);
        Exchange();
        var pc = Rows(_pc);
        pc.Should().OnlyContain(r => r.EndsWith($"|{Now}") || r.EndsWith($"|{Now + 10}"));
        Rows(_mac).Should().Equal(pc);
        for (var i = 0; i < 3; i++) Exchange();
        Rows(_pc).Should().Equal(pc);
        Rows(_mac).Should().Equal(pc);
    }

    [Fact]
    public void Reading_the_same_file_twice_changes_nothing()
    {
        DailyStore.Save(_pc, Own(_pc, "pc"), AtThree, Now);
        var file = Export(_pc);
        Import(file, _mac);
        var before = Rows(_mac);
        _rig.Exec(_mac, "DELETE FROM settings WHERE key LIKE 'sync.imported.%'"); // or it is skipped as unchanged
        Import(file, _mac);
        Rows(_mac).Should().Equal(before);
    }

    [Fact]
    public void A_game_opened_on_the_other_device_is_done_and_names_that_device()
    {
        DailyStore.Save(_pc, Own(_pc, "pc"), new DailySetup(true, 180), Now);
        _rig.Exec(_mac, $"INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc, end_reason) VALUES ({Own(_mac, "mac")}, {Now - 300}, {Now - 200}, {Now - 200}, 'exit')");
        Exchange();
        using var db = _rig.Open(_pc);
        var daily = DailiesQuery.Run(db, DateTimeOffset.FromUnixTimeSeconds(Now), TimeZoneInfo.Utc);
        daily.Left.Should().BeEmpty();
        daily.Done.Should().ContainSingle().Which.DeviceId.Should().Be("mac");
    }

    // ---- odd files ----

    private SqliteConnection OpenSnapshot(string file, out string path)
    {
        path = _rig.P($"snapshot-{Guid.NewGuid():N}.db");
        using (var zip = ZipFile.OpenRead(file)) zip.GetEntry(SyncManifest.DbEntryName)!.ExtractToFile(path);
        var c = new SqliteConnection($"Data Source={path};Pooling=False");
        c.Open();
        return c;
    }

    /// <summary>The PC's snapshot with its database changed by <paramref name="sql"/> and its manifest made to match.</summary>
    private string Tampered(string sql)
    {
        var file = Export(_pc);
        using (var c = OpenSnapshot(file, out var path))
        {
            BackupTestRig.Exec(c, sql);
            c.Close();
            SyncManifest manifest;
            using (var zip = ZipFile.OpenRead(file))
            using (var r = new StreamReader(zip.GetEntry(SyncManifest.EntryName)!.Open())) manifest = SyncManifest.Parse(r.ReadToEnd());
            var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));
            File.Delete(file);
            using var made = ZipFile.Open(file, ZipArchiveMode.Create);
            using (var w = new StreamWriter(made.CreateEntry(SyncManifest.EntryName).Open())) w.Write((manifest with { Hash = hash }).ToJson());
            made.CreateEntryFromFile(path, SyncManifest.DbEntryName);
        }
        return file;
    }

    [Fact]
    public void A_snapshot_without_the_table_is_normal()
    {
        DailyStore.Save(_mac, Own(_mac, "mac"), AtThree, Now);
        Import(Tampered("DROP TABLE app_dailies"), _mac);
        On(_mac, "mac").Should().Be(AtThree);
    }

    [Theory]
    [InlineData("'pc', 'c:\\unknown.exe', '', 1, 60, 'open', 9999999999")]
    [InlineData("'other', 'c:\\game.exe', '', 1, 60, 'open', 9999999999")]
    [InlineData("'pc', 'c:\\game.exe', '', 1, 1440, 'open', 9999999999")]
    [InlineData("'pc', 'c:\\game.exe', '', 1, 'soon', 'open', 9999999999")]
    [InlineData("'pc', 'c:\\game.exe', '', 2, 60, 'open', 9999999999")]
    [InlineData("'pc', 'c:\\game.exe', '', 1, 60, 'tick', 9999999999")]
    [InlineData("'pc', 'c:\\game.exe', '', 1, 60, 'open', 'now'")]
    public void A_row_for_an_unknown_app_or_with_an_invalid_value_is_ignored(string row)
    {
        DailyStore.Save(_mac, Own(_mac, "mac"), AtThree, Now);
        var before = Rows(_mac);
        Import(Tampered($"INSERT INTO app_dailies VALUES ({row})"), _mac);
        Rows(_mac).Should().Equal(before);
    }

    [Fact]
    public void Settings_are_never_in_a_snapshot()
    {
        using var c = OpenSnapshot(Export(_pc), out _);
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT group_concat(name, ',') FROM (SELECT name FROM sqlite_master WHERE type = 'table' ORDER BY name)";
        cmd.ExecuteScalar().Should().Be("app_dailies,apps,cross_device_merges,icons,sessions");
    }

    [Fact]
    public void A_changed_Daily_is_exported_without_waiting_for_the_next_Session()
    {
        var folder = Directory.CreateDirectory(_rig.P("host")).FullName;
        _rig.Exec(_pc, $"INSERT OR REPLACE INTO settings (key, value) VALUES ('sync.enabled', 'true'), ('sync.folder', '{folder}')");
        var now = DateTimeOffset.FromUnixTimeSeconds(Now);
        using var host = new SyncHost(_pc, TimeZoneInfo.Utc, () => now);
        host.Check();
        var file = Path.Combine(folder, "pc.tssync");
        var first = File.ReadAllBytes(file);
        now = now.AddSeconds(15);
        host.Check();
        File.ReadAllBytes(file).Should().Equal(first, "nothing changed");

        DailyStore.Save(_pc, Own(_pc, "pc"), AtThree, Now);
        now = now.AddSeconds(15);
        host.Check();
        File.ReadAllBytes(file).Should().NotEqual(first);
    }

    [Fact]
    public void The_catalogue_stores_a_Daily_on_the_Main_app()
    {
        var catalogue = new AppCatalogue(_pc, null!, null!);
        var merged = _rig.Scalar<long>(_pc, "SELECT id FROM apps WHERE canonical_id IS NOT NULL");
        catalogue.ApplyChange(AppChange.SetDaily(merged, AtThree)).Should().Be(CatalogueOutcome.Done);
        On(_pc, "pc").Should().Be(AtThree);
        On(_pc, "mac").Should().Be(AtThree);
        _rig.Scalar<long>(_pc, "SELECT app_id FROM app_dailies").Should().Be(_rig.Scalar<long>(_pc, "SELECT canonical_id FROM apps WHERE canonical_id IS NOT NULL"));
    }
}

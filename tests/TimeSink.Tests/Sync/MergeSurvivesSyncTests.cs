using TimeSink.Core.Apps;
using TimeSink.Core.Sync;
using TimeSink.Tests.Backup;

namespace TimeSink.Tests.Sync;

/// <summary>
/// A merge of two apps of one device must survive the other device's snapshot, which carries its own, older copy of any of
/// them that was edited by hand (<c>updated_utc &gt; 0</c>) and not always of the app it is merged with.
/// </summary>
public sealed class MergeSurvivesSyncTests : IDisposable
{
    private const string Game = @"c:\silver\game-shipping.exe", Launcher = @"c:\silver\launcher.exe";

    private readonly BackupTestRig _rig = new();
    private readonly string _pc, _mac;
    private int _round;

    public MergeSurvivesSyncTests()
    {
        _pc = Device("pc", "windows", (Game, 1_700_000_000), (Launcher, 0));
        _mac = Device("mac", "macos", ("/Applications/Other.app", 0));
        Sync(_pc, _mac);
        Sync(_mac, _pc);
    }

    public void Dispose() => _rig.Dispose();

    private string Device(string id, string platform, params (string Exe, long Updated)[] apps)
    {
        var path = _rig.NewDb(id + ".db");
        _rig.Exec(path, $"""
            PRAGMA foreign_keys = OFF;
            INSERT OR REPLACE INTO settings (key, value) VALUES ('device.id', '{id}'), ('device.name', '{id}');
            UPDATE devices SET device_id = '{id}', name = '{id}', platform = '{platform}' WHERE is_local = 1;
            PRAGMA foreign_keys = ON;
            """);
        foreach (var (exe, updated) in apps)
            _rig.Exec(path, $"INSERT INTO apps (exe_path, display_name, added_utc, device_id, kind, updated_utc) VALUES ('{exe}', '{exe}', 1700000000, '{id}', 2, {updated});");
        return path;
    }

    private string Export(string db) => SyncWriter.Write(db, _rig.P("sync"), DateTimeOffset.FromUnixTimeSeconds(1_800_000_000 + ++_round));

    private static void Import(string file, string db) => SyncReader.Import(file, db, TimeZoneInfo.Utc).Status.Should().Be(SyncStatus.Success);

    private void Sync(string from, string to) => Import(Export(from), to);

    private long Id(string db, string exe) => _rig.Scalar<long>(db, $"SELECT id FROM apps WHERE exe_path = '{exe}'");

    private string MainOf(string db, string exe) =>
        _rig.Scalar<string>(db, $"SELECT COALESCE((SELECT m.exe_path FROM apps m WHERE m.id = a.canonical_id), 'none') FROM apps a WHERE a.exe_path = '{exe}'");

    private void Merge(string source, string target)
    {
        using var lib = AppLibrary.Open(_pc);
        lib.Merge(Id(_pc, source), Id(_pc, target)).Should().BeTrue();
    }

    /// <summary>The Mac knows of the merge and sends the edited game back, without the launcher it is merged into.</summary>
    [Theory]
    [InlineData(Game, Launcher)]
    [InlineData(Launcher, Game)]
    public void After_the_other_device_has_read_it(string source, string target)
    {
        Merge(source, target);
        for (var i = 0; i < 3; i++)
        {
            Sync(_pc, _mac);
            Sync(_mac, _pc);
        }
        MainOf(_pc, source).Should().Be(target);
        MainOf(_mac, source).Should().Be(target);
    }

    /// <summary>The Mac wrote its file before it read the merge, and holds both apps because both were edited.</summary>
    [Fact]
    public void When_the_other_devices_file_is_older_than_the_merge()
    {
        _rig.Exec(_pc, "UPDATE apps SET updated_utc = 1700000000 WHERE device_id = 'pc'");
        Sync(_pc, _mac);
        var older = Export(_mac);
        Merge(Game, Launcher);
        Import(older, _pc);
        MainOf(_pc, Game).Should().Be(Launcher);
    }

    /// <summary>The same the other way round: an app taken out of its group is not put back by an older file.</summary>
    [Fact]
    public void An_unmerge_is_not_undone_by_an_older_file()
    {
        _rig.Exec(_pc, "UPDATE apps SET updated_utc = 1700000000 WHERE device_id = 'pc'");
        Merge(Game, Launcher);
        Sync(_pc, _mac);
        var older = Export(_mac);
        using (var lib = AppLibrary.Open(_pc)) lib.Unmerge(Id(_pc, Game));
        Import(older, _pc);
        MainOf(_pc, Game).Should().Be("none");

        Sync(_pc, _mac);
        MainOf(_mac, Game).Should().Be("none", "the device that owns both apps decides");
    }
}
